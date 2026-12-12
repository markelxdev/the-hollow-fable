using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Crea el mezclador HF_Mixer por código. Unity no tiene API pública para crear un AudioMixer,
    /// así que se usa la API interna del editor (UnityEditor.Audio.AudioMixerController) por reflexión:
    /// grupos Master → Music, Ambience, SFX, UI; volúmenes expuestos (VolMaster, VolMusic, VolAmbience,
    /// VolSFX, VolUI) para Opciones; y snapshots Exterior, Interior y Atrio.
    /// Si la reflexión falla, avisa en el log y el juego sigue sin grupos (AudioService lo tolera).
    /// Para crearlo a mano: Assets > Create > Audio Mixer en Resources/Audio con ese nombre, grupos y snapshots.
    /// </summary>
    public static class AudioMixerBuilder
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // Volumen (dB) de cada grupo por snapshot: Music, Ambience, SFX, UI.
        static readonly (string name, float[] db)[] Snapshots =
        {
            ("Exterior", new[] { -3f, 0f, 0f, 0f }),
            ("Interior", new[] { -1f, -5f, 0f, 0f }),
            ("Atrio", new[] { 0f, -8f, -1f, 0f }),
        };

        static readonly string[] Groups = { "Music", "Ambience", "SFX", "UI" };

        public static void Build(string path)
        {
            try
            {
                RetroAssetKit.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);

                var asm = typeof(Editor).Assembly;
                var ctrlT = asm.GetType("UnityEditor.Audio.AudioMixerController", true);
                var groupT = asm.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
                var snapT = asm.GetType("UnityEditor.Audio.AudioMixerSnapshotController", true);

                var ctrl = ctrlT.GetMethod("CreateMixerControllerAtPath", All).Invoke(null, new object[] { path });
                var master = ctrlT.GetProperty("masterGroup", All).GetValue(ctrl);
                var createGroup = ctrlT.GetMethod("CreateNewGroup", All);
                var addChild = ctrlT.GetMethod("AddChildToParent", All);

                var groups = new object[Groups.Length];
                for (int i = 0; i < Groups.Length; i++)
                {
                    groups[i] = createGroup.Invoke(ctrl, new object[] { Groups[i], false });
                    addChild.Invoke(ctrl, new[] { groups[i], master });
                }

                Expose(asm, ctrlT, groupT, ctrl, master, "VolMaster");
                for (int i = 0; i < Groups.Length; i++) Expose(asm, ctrlT, groupT, ctrl, groups[i], "Vol" + Groups[i]);

                // Snapshots: el primero es el que trae el mezclador; los demás se clonan de él.
                var targetProp = ctrlT.GetProperty("TargetSnapshot", All);
                var clone = ctrlT.GetMethod("CloneNewSnapshotFromTarget", All);
                var setVolume = groupT.GetMethod("SetValueForVolume", All);
                var snapshotsProp = ctrlT.GetProperty("snapshots", All);
                var first = ((Array)snapshotsProp.GetValue(ctrl)).GetValue(0);
                for (int s = 0; s < Snapshots.Length; s++)
                {
                    targetProp.SetValue(ctrl, first);
                    if (s > 0) clone.Invoke(ctrl, new object[] { false });
                    var arr = (Array)snapshotsProp.GetValue(ctrl);
                    var snap = s == 0 ? first : arr.GetValue(arr.Length - 1);
                    ((UnityEngine.Object)snap).name = Snapshots[s].name;
                    for (int g = 0; g < Groups.Length; g++)
                        setVolume.Invoke(groups[g], new[] { ctrl, snap, (object)Snapshots[s].db[g] });
                }
                targetProp.SetValue(ctrl, first);
                var startProp = ctrlT.GetProperty("startSnapshot", All);
                if (startProp != null && startProp.CanWrite) startProp.SetValue(ctrl, first);

                EditorUtility.SetDirty((UnityEngine.Object)ctrl);
                AssetDatabase.SaveAssets();
                Debug.Log("[HollowFable] Mezclador creado: " + path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HollowFable] No se pudo crear el mezclador por código (" + (e.InnerException ?? e).Message +
                                 "). Créalo a mano en " + path + " con grupos Music, Ambience, SFX, UI y snapshots Exterior, Interior, Atrio.");
            }
        }

        static void Expose(Assembly asm, Type ctrlT, Type groupT, object ctrl, object group, string name)
        {
            try
            {
                var guid = groupT.GetMethod("GetGUIDForVolume", All).Invoke(group, null);
                var pathT = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
                var paramPath = Activator.CreateInstance(pathT, All, null, new[] { group, guid }, null);
                ctrlT.GetMethod("AddExposedParameter", All).Invoke(ctrl, new[] { paramPath });
                // El nombre del parámetro expuesto queda como "MyExposedParam N": se renombra.
                var exposedProp = ctrlT.GetProperty("exposedParameters", All);
                var arr = (Array)exposedProp.GetValue(ctrl);
                for (int i = 0; i < arr.Length; i++)
                {
                    var p = arr.GetValue(i);
                    var gf = p.GetType().GetField("guid", All);
                    if (gf != null && gf.GetValue(p).Equals(guid))
                    {
                        p.GetType().GetField("name", All).SetValue(p, name);
                        arr.SetValue(p, i);
                    }
                }
                exposedProp.SetValue(ctrl, arr);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HollowFable] Parámetro " + name + " no expuesto: " + (e.InnerException ?? e).Message);
            }
        }
    }
}
