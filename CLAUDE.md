# Four Pillars: reglas para trabajar en el repo

Unity 6000.7.1f1, URP, PC Windows. El proyecto en la página es `warbound`, con el conector Projects.

## Antes de tocar algo

1. `ver_proyecto`, `ver_contexto` y las guías `commits` y `comunicacion`.
2. Tomar una tarea con `tomar_tarea` y declarar los archivos. Si la reserva se rechaza, no editarlos.
3. Trabajar en la rama de la tarea, salida del último `main`. Nunca directo en `main`.
4. Antes de subir: `Tools/check.ps1` con el editor cerrado. Si el editor está abierto con este proyecto, usar los tests desde Unity.
5. Abrir un pull request a `main` y cerrar con `terminar_tarea` y su link.

## Para no pisarse

- Una escena, un prefab o un binario lo edita una sola sesión a la vez. Se reserva por archivo.
- `Match.unity` es la lógica y `Arena_FourPillars.unity` es el escenario. No mezclar.
- Preferir prefabs chicos a objetos sueltos en una escena.
- Para probar, cada uno usa su escena en `Assets/Scenes/Sandbox`.
- `ProjectSettings/` y `Packages/` se tocan solo con esos archivos reservados.
- Cada archivo de `Assets` va con su `.meta`, en el mismo commit. Mover o renombrar desde Unity, o mover también el `.meta`.

## Carpetas

- `Assets/Art`: Characters, Outfits, Arena, Animations, Icons, UI
- `Assets/Audio`, `Data`, `Prefabs`, `Scenes`, `Shaders`, `VFX`
- `Assets/Settings`: URP, volúmenes y controles
- `Assets/StreamingAssets`: `balance.json`, descargado de la página
- `Assets/Scripts/<Módulo>`, un ensamblado por módulo
- `Assets/Tests/EditMode` y `PlayMode`

## Código

| Módulo | Qué va | Regla |
| --- | --- | --- |
| Core | Fórmulas y definiciones de datos | C# puro, sin UnityEngine |
| Combat | Habilidades, estados, recursos, objetivos | Solo corre en el servidor |
| Match | Rondas, series y carga de la arena | |
| Net | Salas, RPC, sincronización | El único que usa Netcode |
| Presentation | Animación, efectos, audio, cámara | Muestra; no decide el juego |
| UI | Menús, HUD, talentos | |
| Training | Modo entrenamiento | |
| Editor | Herramientas del menú **Four Pillars** | |

- Código, nombres de archivo y comentarios en inglés. Textos del juego en español.
- Ningún número de balance en el código: salen de `balance.json`, según la guía `balance`.
- Entrar en Play no recarga el dominio, así que los campos `static` conservan su valor entre una prueba y otra. Reiniciarlos con `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
- La capa `LoSBlocker` corta la línea de visión.
- Cada versión que se publica sube `bundleVersion`, y ese número es el `version` de `publicar_version`. Si no coinciden, el aviso de versión nueva del menú se equivoca.

## Arena

Origen en el centro, 1 unidad = 1 m. Suelo de 46 m (X) por 64 m (Z). `Greybox` es provisorio: se borra cuando entra el modelo, que respeta los nombres `Arena_Floor` y `Arena_Pillar_01` a `04`.
