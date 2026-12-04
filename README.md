# Asfalto Rebelde

Trabajo Final de **Optimización de Videojuegos** (UADE). Juego de persecución en Unity 2023.2 (URP): el jugador maneja por una ciudad 3D mientras oleadas de patrulleros intentan atraparlo.

- **Plataforma evaluada:** build Standalone (Windows), con objetivo de 60 FPS (16,67 ms por frame). También se puede generar una build de Android.
- **Escenas:** `MainMenu` (menú inicial), `Garage` (elección de auto) y `SampleScene` (partida).

## Cómo se juega

- **A / D** o el volante en pantalla para doblar, **Shift** o el botón de freno para derrapar, **Esc** para pausar. El auto avanza solo.
- **Victoria:** sobrevivir todas las oleadas.
- **Derrota:** quedarse sin vida (los patrulleros sacan vida al chocar).
- **Ataque:** al agarrar una pastilla de poder, el jugador es invulnerable y más rápido por unos segundos, los patrulleros escapan y chocarlos les saca vida. Al morir explotan y suman puntos.

## Dónde está cada requisito de la consigna

| Requisito | Implementación |
|---|---|
| Waves | `WaveSystem` + `WaveSettings`: varias oleadas seguidas; cada una tiene más patrulleros a la vez, más velocidad y puede tener más vida. Detecta el fin de cada oleada (por tiempo), muestra una transición y arranca la siguiente sola. |
| Enemigos | `EnemyController`: vida, movimiento por NavMesh, árbol de decisiones (patrullar, buscar, perseguir, embestir, escapar), condición de muerte e interacción con el jugador. |
| Victoria / derrota | Victoria al completar la última oleada (`ICombatEvents.OnAllWavesCompleted`). Derrota cuando la vida del jugador llega a 0. |
| Ataque del jugador | `PowerUpSystem` (pastillas de poder) + `CombatSystem.HandlePlayerCollision`. |
| Efectos visuales | `ExplosionEffects` (partículas con pool), luces de sirena, humo del derrape. |
| UI in-game | Oleada actual, vida, tiempo de la oleada, puntos, poder restante, FPS, victoria y derrota. |
| UI de inicio y pausa | Menú inicial con jugar y salir. La pausa frena el grupo de gameplay en el Custom Update Manager y además pone `Time.timeScale` en 0. |
| Asset importado | Ciudad 3D, pack de materiales, efectos de humo y luces de terceros. |
| Luces y sombras | Luz direccional con sombras, luces de calle y de sirenas. |

## Arquitectura

- **3 MonoBehaviours propios:** `Bootstrap`, `GameManager` y `TutorialManager`. Todo lo demás son clases puras de C#.
- **Un solo Singleton:** `Bootstrap` (composition root). Registra los servicios en el `ServiceLocator` y no se usa para acceder a otros sistemas.
- **Servicios registrados:** `IGameAudio`, `IAudioSettings`, `IFrameRateDisplay` e `IGameplayControl`.
- **Comunicación por interfaces:** `IEnemySpawner` (oleadas → patrulleros), `IPlayerPower` (poder → patrulleros), `IPlayerHealth`, `IPointsCounter` e `ICombatEvents` (combate → GameManager).
- **Configuración en clases serializables** (`EnemySettings`, `WaveSettings`, `LineOfSight`, etc.), para que ningún script pase de 10 campos expuestos.
- No se usa `Update`, `FixedUpdate`, `LateUpdate` ni `FindObjectOfType`.

## Custom Update Manager

`CustomUpdateManager` + `UpdateLane` + `IUpdatable` / `IFixedUpdatable` / `ILateUpdatable`:

- Se engancha una sola vez en el PlayerLoop de Unity, en tres fases: frame, física y render.
- **Registro:** los sistemas se registran y se dan de baja con `RegisterUpdate`, `RegisterPhysics`, `RegisterRender` y `Unregister`. Las altas y bajas se aplican al empezar la vuelta siguiente, para no modificar las listas mientras se recorren.
- **Orden:** cada sistema tiene una prioridad (más baja = corre antes).
- **Frecuencia:** con `interval` un sistema pasa a ser no frecuente. Los no frecuentes se reparten en distintos frames para que no coincidan y generen picos. Ejemplos: el reloj corre cada 0,1 s y el contador de FPS cada 0,5 s.
- **Pausa:** por grupo (`Gameplay` / `Interface`) o por sistema.

## Object Pooling

| Pool | Qué guarda | Tamaño |
|---|---|---|
| `EnemyPool` | Patrulleros | La oleada más grande |
| `GameObjectPool` (pastillas) | Pastillas de poder | 1 |
| `GameObjectPool` (explosiones) | Partículas de explosión | 4 |

Todo se crea una sola vez al cargar la escena. Durante la partida los objetos solo se prenden y se apagan. Los patrulleros que quedan lejos del jugador vuelven al pool y salen de nuevo cerca de él, sin crear nada nuevo.

**Comparación con una versión con `Instantiate()` / `Destroy()`:**

- **Sin pool**, cada patrullero que entra a la calle sería un `Instantiate` del prefab completo: malla, Rigidbody, collider, luces de sirena, dos AudioSource y la configuración de navegación. Cada patrullero que muere o se recicla sería un `Destroy`. Con varias oleadas y el reciclado constante, eso son muchas creaciones y destrucciones por minuto, que traen:
  - picos de CPU en el frame en que se crean;
  - basura para el Garbage Collector por cada objeto destruido;
  - memoria que sube y baja durante la partida.
- **Con pool**, el costo de creación se paga una sola vez, en la carga. En gameplay no hay `Instantiate` ni `Destroy`, los enemigos no generan GC Alloc, y la cantidad de objetos en memoria es la misma al principio y al final de la partida. Eso es lo que muestran la columna GC Alloc del CPU Profiler y la comparación de los dos snapshots del Memory Profiler.

## Otras optimizaciones aplicadas

- **Escenario:** la ciudad está marcada como Static, así que entra en el batching y en el culling.
- **Aparición de patrulleros:**
  - Usan una lista de lugares sobre las calles armada una sola vez.
  - Se descartan los lugares que la cámara ve, con el test manual de frustum (`GeometryUtility`), sobre un array de planos reutilizado (Non Alloc).
- **Tareas espaciadas:** el árbol de decisiones de cada patrullero se evalúa cada 0,2 s, desfasado entre patrulleros. El reciclado lejano se revisa cada 0,5 s.
- **UI:** los textos (oleada, poder) se reescriben solo cuando cambia el valor, para no reconstruir el Canvas en cada frame.
- **Materiales:** el cambio de material con poder usa `sharedMaterial`, que no crea copias del material.
- **Audio:**
  - Solo los 3 patrulleros más cercanos suenan.
  - Los botones se enganchan recorriendo las raíces de la escena cargada, con listas reutilizadas, sin `FindObjectsByType`.

## Warnings de paquetes importados

La consigna permite ignorar warnings de paquetes importados si están identificados y justificados.

- **Light Expert** (`Assets/Light Expert`): usa `FindObjectOfType` / `FindObjectsOfType`, APIs que Unity 2023 marcó como obsoletas (CS0618). No es código del equipo y no afecta el juego: de ese paquete solo se usa la clase de datos `LightMaster.TimerLightVariables` para el parpadeo de las sirenas. `LightManager` y `LightAction` no están en ninguna escena.
- **SoftEffects:** sus warnings se corrigieron.
- **Escena de ejemplo de Tomerinio:** se eliminó porque el juego no la usa.

## Evidencia de profiling

La evidencia de profiling se entrega junto con el proyecto:

- capturas del CPU Usage Profiler durante oleadas avanzadas, con la categoría GC y el conteo de Draw Calls;
- dos snapshots del Memory Profiler tomados en distintos momentos de la partida, para comparar y descartar memory leaks;
- la comparación del Object Pooling de la sección anterior.

Las mediciones se hacen sin objetos seleccionados en el Editor (el Inspector abierto agrega costo de `EditorLoop`) o directamente en la build.
