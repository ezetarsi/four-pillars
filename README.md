# Four Pillars

Juego de arenas PvP en tercera persona. Unity **6000.7.1f1** (6.7.1f1) con URP.

Las tareas, el balance y el arte están en [la página del equipo](https://projects.ezetarsi.com.ar).

## Abrirlo por primera vez

1. Instalar Unity **6000.7.1f1** desde Unity Hub. Tiene que ser esa versión exacta.
2. Instalar [Git](https://git-scm.com/downloads), que en Windows ya trae Git LFS, y correr una vez:
   ```
   git lfs install
   ```
3. Clonar el repo:
   ```
   git clone https://github.com/ezetarsi/four-pillars.git
   ```
4. En Unity Hub: **Add > Add project from disk** y elegir la carpeta `four-pillars`. La primera vez tarda varios minutos, porque Unity arma su carpeta `Library`.
5. En el menú de Unity: **Four Pillars > Open Match + Arena**, y Play. Se ve la arena provisoria: el piso y los cuatro pilares.

Para trabajar con Claude, abrir Claude Code en esta misma carpeta. Las reglas están en [CLAUDE.md](CLAUDE.md).

## Escenas

| Escena | Qué tiene |
| --- | --- |
| `Boot` | Arranque. Pasa sola al menú |
| `MainMenu` | Menú principal |
| `Match` | Cámara y lógica de la partida. Carga la arena encima |
| `Arenas/Arena_FourPillars` | Solo el escenario y su luz |
| `Sandbox/Sandbox_Eze`, `Sandbox/Sandbox_Seba` | Para probar cosas. Cada uno usa la suya |

## Comprobar antes de subir

Con el editor cerrado:

```
powershell -ExecutionPolicy Bypass -File Tools/check.ps1
```

Compila y corre los tests.

## Compilar para Windows

Con el editor cerrado, o desde Unity con **Four Pillars > Build Windows**:

```
powershell -ExecutionPolicy Bypass -File Tools/build.ps1
```

Queda en `Builds/Windows/Four Pillars.exe`, que no se sube al repo. Para pasárselo a alguien hace falta la carpeta `Windows` entera.

Antes de compilar una versión para la página, subir `bundleVersion` (**Project Settings > Player > Version**) y publicarla con ese mismo número como nombre. El juego compara los dos al abrirse: si la página tiene uno mayor, ofrece actualizar y baja solo lo que cambió. Si no coinciden, ofrece una versión que ya está instalada.

## Jugar online

En el menú, **Jugar online**. Uno crea la partida y le pasa el código al otro. Los dos necesitan la misma versión del juego y del balance. Usa Unity Relay, así que el proyecto tiene que estar vinculado a Unity Cloud.

Para probar con dos copias en la misma PC, sin internet, abrir las dos con `-direct`. El código es `LOCAL1`. Para probar Relay con dos copias en la misma PC, abrir una con `-profile otro`.
