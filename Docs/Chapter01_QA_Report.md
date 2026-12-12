# Capítulo I — informe de QA (bloque H)

Fecha: 2026-12-12 · rama `markel/bloque-h` · Unity 6000.6.12f1 · build de Windows.

## Cómo se ha probado

- **Automática**: `sh tools/regenerar.sh --qa`. Regenera las escenas, hace la build de Windows y ejecuta el
  recorrido `-hfCapture`. Este recorrido juega el capítulo entero con atajos de prueba:
  - teletransporta al jugador;
  - pulsa los botones desde el código;
  - mata a los jefes con `Kill()`.

  Comprueba estado, guardado, puertas, diálogos y textos, pero **no la habilidad de juego**: ni la dificultad del
  combate, ni las colisiones al caminar, ni la cámara en movimiento.
- **Recorrido del plano** (`Logs/layout_report.txt`): 41/41 enlaces del JSON transitables por el suelo. Hay un aviso:
  el ancla V_BRIDGE_LEVER está 1 m fuera de la huella de V-S2.
- **No hay pruebas de Editor ni PlayMode** (Unity Test Framework): el proyecto no las tiene.
- **Nadie ha jugado el capítulo a mano en este bloque.**
- Hardware: AMD Ryzen 7 5700X, NVIDIA RTX 4060, 32 GB. Ventana 1280×720, vSync 1, monitor de 165 Hz.

## Resultado

| Ejecución | Resultado |
|---|---|
| Recorrido limpio (build del bloque H) | **0 errores, 155 OK** |
| `sh tools/regenerar.sh --qa` (mismo código) | 8 fallos, 147 OK. **Interferencia externa**: el log registra una pulsación real de `Escape` a los 99 s, que abre la pausa y para el tiempo del juego. Todos los fallos son posteriores y dependen del tiempo. |
| Ejecución anterior | 1 fallo, coincidiendo con clics reales de ratón en la ventana |

Conclusión: el recorrido pasa entero sin errores **si nadie toca el ordenador** mientras corre.
No hay excepciones repetidas en ninguna ejecución.

## Casos del apartado 13

**OK** = lo comprueba la QA automática y pasa · **Parcial** = solo una parte · **No ejecutado** = pendiente.

### A. Arranque
| Caso | Estado | Notas |
|---|---|---|
| Nueva partida, prólogo completo y saltado | OK | Se salta desde el menú y desde la partida nueva; reproducción completa de 26 s no cronometrada |
| Idioma | OK | Menú e interfaz en inglés; todo texto mostrado tiene traducción |
| Teclado y mando | Parcial | Se registran los dispositivos y los iconos de PS4 con mando; sin partida real con mando |
| Control activo solo tras el spawn; sin duplicar jugador | Parcial | Spawn en C00 (60, −4, 15) correcto; no se cuenta el número de jugadores |
| C00 seguro al salir y cargar | No ejecutado | |

### B. Escala y recorrido
| Caso | Estado | Notas |
|---|---|---|
| Enlaces del JSON transitables | OK | 41/41 por el suelo (WalkCheck del constructor) |
| Escala 2,12 m, puertas, cámara | No ejecutado | Revisado solo en capturas |
| Colisiones huecas, rampas >25°, huecos de ascensor | No ejecutado | |
| Saltos al jefe desde el mirador, lock-on en columna y techo | No ejecutado | |

### C. Enemigos
| Caso | Estado | Notas |
|---|---|---|
| Élite no reaparece; jefes tampoco | OK | |
| Neutrales no atacan; procesión oración y marcha | OK | Ciclo de V03 con AVISO, MARCHA y ORACIÓN |
| Límite de adds | OK | El Rey convoca 2 a la vez |
| CAP03 proyectil, CAP06 cono, VAL02 retirada, VAL06 aterrizaje | No ejecutado | Esos enemigos usan el Hueco genérico (ver backlog) |
| Hitbox una vez, ventanas y parry a 30/60 FPS, sin daño durante la carga | No ejecutado | |

### D. Santuarios y muerte
| Caso | Estado | Notas |
|---|---|---|
| Descubrir y descansar | OK | SANT_C_01 |
| Viajar; rechazar santuario no descubierto u otra región | No ejecutado | El código solo lista santuarios descubiertos de la región |
| Muerte: Ecos en el suelo, recuperables una vez | OK | Lógica de partida, sin matar al jugador del recorrido |
| Segunda muerte sustituye el depósito | OK | |
| No se pierden sello ni nivel | OK | |
| Muerte antes del primer santuario, caída al vacío | No ejecutado | |
| Compra fallida, cuatro atributos exactos | OK | |

### E. P00
| Caso | Estado | Notas |
|---|---|---|
| C_GATE_BELL y C_GATE_SHORTCUT permanentes; palanca en el lado lejano | OK | |
| Derrota del Sacristán guardada sin sello P00 | OK | |
| Cruzar el marco: sello P00 una sola vez, P01 elegible | OK | Repetir la salida no duplica |
| Rito y salir del juego antes de cruzar | No ejecutado | |
| Simular error de carga del Atrio | No ejecutado | |
| Revisita de P00 reparada | OK | Llegada en C09; el jefe no vuelve |

### F. Atrio
| Caso | Estado | Notas |
|---|---|---|
| Maevra: primera línea, opciones, cerrar y repetir | OK | |
| Libro, forja sin herrero, Nym | OK | |
| Stock persistente | No ejecutado | |
| P02–P09 sellados; entrada directa sellada | OK | P01 directo sin abrir → devuelto a la Capilla |
| P01 entrar y salir antes del jefe sin abrir el siguiente | OK | |

### G. Valle bajo
| Caso | Estado | Notas |
|---|---|---|
| Ciclo de V03 y reja permanente tras la campana | OK | Con el jugador muerto: no ejecutado |
| Campana de V04: peregrino y serpiente | OK | «No atraviesa la pared»: no ejecutado |
| Puente solo desde el molino, permanente | OK | |
| Ovejas: las tres juntas y repetir la campana | OK | Una por una, reiniciar, agresión: no ejecutado |
| La insignia no confirma identidad | OK | Por diseño de los textos |
| Osric sin encuentro no rompe la quest | No ejecutado | |

### H. Torre
| Caso | Estado | Notas |
|---|---|---|
| Campana de T2 abre la pasarela para siempre | OK | |
| Ascensor detenido hasta la palanca | OK | |
| Ascensor llamado desde los dos pisos | No ejecutado | No hay botones de llamada (backlog) |
| Guardar en movimiento, descenso sin salto, S4→jefe <10 s | No ejecutado | |
| Bypass por salto, viaje, cierre de puerta | No ejecutado | |

### I. Rey de los Peregrinos
| Caso | Estado | Notas |
|---|---|---|
| Llamada interrumpida con BELL_A; llamada completa con adds | OK | |
| Combate real con y sin campanas, campana fuera de ventana | Parcial | Fuera de ventana solo suena (código); sin combate real |
| Guardar y cargar tras el Rey y antes de la cuerda | OK | Rey vencido, sin sello ni P02 |
| Liberar la cuerda: reparación, sello, P01-FACT | OK | El hechizo de resonancia no existe (backlog) |
| Repetir la cuerda no duplica | OK | |
| Cerrar tras la cuerda: presentación de P02 pendiente | OK | |
| Volver por el marco final; P02 se presenta una sola vez | OK | Volver por V00 o por un santuario: no ejecutado |
| Conservar la vigilia no reactiva el ciclo | OK | La procesión se queda en oración |
| Sin doble XP | Parcial | Ecos sin cambio al repetir la cuerda; los Ecos del jefe no se comprueban |

### J. Revisita
| Caso | Estado | Notas |
|---|---|---|
| Puertas, puente, jefes y procesión persistentes | OK | |
| Osric invitado: deja el Valle, una sola copia en el Atrio | OK | |
| Rechazar la invitación y aceptarla después | No ejecutado | |
| P02 abierto muestra «Fin del capítulo disponible» y no se cruza; P03+ inaccesibles | OK | |

### K. Narrativa y textos
| Caso | Estado | Notas |
|---|---|---|
| Hechos clave en el libro (P00, cuadros reales, orden de la corona, P01-FACT) | OK | |
| Todo texto mostrado tiene inglés | OK | El constructor del capítulo tiene 0 frases sin traducir (revisión estática) |
| Sin nombres reservados en textos mostrados ni en `en.txt` | OK | Solo se buscan nombres, no ideas |
| Comprensión del jugador sin logs opcionales | No ejecutado | Necesita personas |
| Señales no solo por color o audio | No ejecutado | |

### L. Medición
| Medida | Estado | Valor |
|---|---|---|
| FPS por escena (3 s quietos) | OK | Cripta 66–165, Atrio 165, Valle 165. La cripta baja en algunas ejecuciones, justo tras cargar la primera escena. Todo con arte provisional |
| GC y memoria | No ejecutado | |
| Duración por zona, muertes, tiempos entre santuarios y por intento de jefe, atajo sin guía | No ejecutado | El recorrido teletransporta: hace falta un playtest humano |

## Definition of Done

Comprobado de forma automática: iniciar, despertar, explorar P00, abrir el atajo, vencer al Sacristán, tocar la
campana, cruzar el marco, conocer el Atrio, entrar al Valle, la regla de las campanas, aldea, campos y torre con sus
atajos, vencer al Rey, liberar la cuerda, volver al Atrio, ver P02 abierto sin entrar, guardar y cargar, y revisitar.
No hay excepciones repetidas ni duplicación de Ecos o sellos en lo probado.

**No se puede dar por hecho todavía**: que se juegue sin softlocks, porque nadie lo ha jugado a mano. Faltan también
las mediciones del apartado L y los casos marcados «No ejecutado».

## Archivos principales del capítulo

- Constructor: `Assets/HollowFable/Editor/HollowFableBuilder*.cs`. Escenas, prefabs y contenido de P00, Atrio y P01
  desde `Docs/Chapter01/*_Layout.json`.
- Progreso: `Scripts/Fables/` (catálogo, estado y servicio de progresión) y `Scripts/Core/Services/` (partida,
  guardado, transiciones, idioma).
- Mundo: `Scripts/World/`:
  - santuarios, marcos y campanas;
  - procesión, ovejas, NPC y libro;
  - forja, Rey (`KingRite`, `KingBell`).
- Interfaz: `Scripts/UI/` (menú y prólogo, pausa, santuario, tienda, elecciones).
- QA: `Scripts/Core/AutoCapture.cs`. Textos en inglés: `Resources/Localization/en.txt`.

## Backlog (por prioridad)

1. **Playtest humano completo** con mando: softlocks, cámara, colisiones, escala, dificultad y mediciones del
   apartado L.
2. **Casos «No ejecutado»** que se pueden automatizar:
   - muerte real del jugador y respawn;
   - rechazo de viaje;
   - rechazar y luego aceptar a Osric;
   - stock del vendedor;
   - volver por V00 o por un santuario;
   - error de carga del Atrio.
3. Que la QA ignore el teclado y el ratón reales mientras corre, para que no la estropee usar el ordenador.
4. Enemigos propios del capítulo: CAP02 polillas, CAP04 velas andantes, CAP03/05/06 y VAL02/06. Hoy son el Hueco
   genérico. La serpiente es un Hueco aplanado y las viudas no vuelan.
5. Rey: KING_MARCH, KING_RITE, KING_DOUBLE y KING_KNEEL; procesión visual del patio; botones de llamada del ascensor.
6. Sistemas que faltan: hechizo de resonancia, lanza y catalizador, materiales de forja.
7. Arte y audio finales:
   - modelos del Rey, peregrinos, Osric y NPC;
   - ilustraciones y voz del prólogo, más la toma en juego final;
   - voz de Maevra.
   Repetir las medidas de FPS con el arte final.
8. Detalles:
   - ovejas sin colisión con la cerca;
   - el vendedor no cambia de línea tras reparar;
   - texto automático en el arco de T1;
   - el ancla V_BRIDGE_LEVER está 1 m fuera de V-S2.
9. Pruebas de Editor y PlayMode con el Unity Test Framework (hoy solo hay el recorrido en la build).
