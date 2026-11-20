# PES 2017 CMD ⚽🎮
### Simulador Táctico de Fútbol para Consola en C# (Windows · Linux · macOS · WSL)

**PES 2017 CMD** es un videojuego de fútbol táctico de consola (120x40 celdas) desarrollado en C# puro sin dependencias externas, optimizado con un motor gráfico de **doble búfer diferencial anti-parpadeo** a **30 FPS fijos** (33.3 ms/frame) y compensación isotrópica para la relación de aspecto 2:1 característica de las fuentes de terminal.

El render usa **secuencias ANSI** (color de 256 tonos) sobre la API estándar del terminal, por lo que funciona igual en Windows Terminal / consola VT de Windows 10+, en `gnome-terminal`, `iTerm2`, `kitty`, `alacritty` y WSL. En consolas de Windows sin soporte VT, el juego cae automáticamente al render clásico de 16 colores.

---

## 🌟 Características Principales

- **Game Loop Determinista a 30 FPS**: Temporizado con `System.Diagnostics.Stopwatch` para una física y simulación fluida.
- **Pipeline Gráfico Diferencial (Anti-Flicker)**: Actualiza celda a celda únicamente los caracteres y colores modificados entre el `FrontBuffer` y el `BackBuffer`, reduciendo el redibujado al 2% de la pantalla por frame.
- **Render ANSI de 256 colores multiplataforma**: en lugar de cuatro llamadas a la API de consola por tramo, se emite **una sola escritura por frame** (`ESC[<fila>;<col>H` + `38;5;N` + `48;5;M`). Césped con franjas de dos verdes y textura integrada en las líneas.
- **Entrada portátil**: `GetAsyncKeyState` en Windows (estado real de la tecla) y lector ANSI con ventana de *tecla mantenida* en Linux/macOS, donde los terminales solo mandan autorepetición.
- **Métrica Compensada Isotrópica (Aspecto 2:1)**:
  - Distancias visuales euclidianas compensadas: $\text{distVisual} = \sqrt{\Delta x^2 + (\Delta y \cdot 1.8)^2}$.
  - Integración de desplazamiento vertical en jugadores y balón con compresión $Y \times 0.55$.
  - Corrección de puntería vertical (`Ball.AimDeltaY`) para disparos desde las bandas.
- **IA Táctica con Steering Ponderado y FSM de 7 Estados**:
  - Comportamientos: *Seek*, *Arrive*, *Separation*, *Cover*, *Intercept* y *HoldLine*.
  - Máquina de estados finita por jugador: `Positioning`, `Press`, `Cover`, `Mark`, `Support`, `HoldLine`, `Recover`.
  - Capa de coordinación de equipo con histéresis temporal ($5-10$ frames) y espacial ($\Delta d = 3.2$).
  - Prevención de apilamiento en vértices con repulsión zonal y desmarques sinusoidales alternados.
- **Cinemática Balística con Fricción Progresiva No Lineal**:
  - `Ball.PredictBallPosition(frames)`: integra paso a paso la resistencia dinámica del césped ($0.965$ en alta velocidad, $0.940$ en media y $0.880$ en frenado).
  - `PredictGoalLineIntersection`: cálculo de cruce exacto en la línea de gol, tiempo de llegada y velocidad residual.
  - **Efecto Magnus (`Ball.Spin`)**: el balón curva al golpearlo con el lateral del pie; el giro se modela igual en la simulación real y en la predicción del portero, para que la atajada siga siendo justa.
  - Porteros con decisiones dinámicas:
    - **Tiros lejanos**: El arquero se posiciona con antelación y embolsa el balón sin dar rebote (*Catch Save* al 95%).
    - **Tiros a quemarropa**: Estiradas extremas y desvíos forzados a córner (*Parry Save* al 35-45%).
    - **Rush Out (Mano a Mano)**: Si un delantero queda solo frente al marco, el arquero achica agresivamente y se lanza a sus pies ($dist \le 2.5$).
- **Sistema de Dificultad Escalable (`DifficultyProfile`)**:
  - 4 niveles: **Fácil, Normal, Difícil y Leyenda**.
  - Parámetros desacoplados de la velocidad base: *reactionDelayFrames* (0 a 10 frames), *perceptionNoise*, *decisionNoise*, *pressAggression*, *coverQuality*, *passLaneAwareness*, *interceptionRadius*, *anticipationFrames* y *teamworkUpdateFrames*.
  - Dificultad Dinámica adaptativa (Rubber-Banding suave si el marcador difiere en 2+ goles).
- **Resistencia que se nota**: la stamina no solo habilita el sprint; con la barra vacía el jugador (y la IA) rinde hasta un 25% menos de velocidad, así que administrar el esfuerzo cambia el partido.
- **Reglas de juego**: saques de banda, de arco y **de esquina**. El córner se decide por el último jugador que tocó el balón: si lo despejó el que defiende, es córner para el rival.
- **Cambio automático de jugador en defensa**: mientras el rival tiene el balón, el cursor pasa solo al compañero mejor colocado, anticipando la posición futura del balón (`PredictPosition`). El cambio manual (**Q**) manda durante medio segundo, así que nunca se pelea con tu elección.
- **Interfaz Inspirada en PES 2017**:
  - Menú ASCII interactivo con selector de equipos (**Barcelona, Real Madrid, Venezuela, Argentina**) con multiplicadores de velocidad y potencia de tiro reales.
  - HUD superior en vivo: marcador, reloj del partido (1er y 2do tiempo), radar táctico, nombre del portador y barras de stamina y potencia de tiro.
  - Banners animados de eventos: ¡GOOOOL! y pitido final.
  - **Tanda de Penales Interactiva**: Modalidad de desempate con selección de cuadrante, potencia oscilante y estiradas del arquero.

---

## 🎮 Controles Clásicos de Partido

| Tecla | Acción en Posesión (Ataque) | Acción sin Balón (Defensa) |
| :---: | :--- | :--- |
| **W, A, S, D** o **Flechas** | Mover jugador activo en 8 direcciones | Mover jugador activo en 8 direcciones |
| **E** | Sprint acelerado (consume barra de Stamina) | Sprint acelerado (consume barra de Stamina) |
| **Q** | Cambio manual de cursor al compañero más cercano | Cambio manual de cursor (en defensa también cambia solo) |
| **S** | **Pase Raso Directo** hacia la dirección apuntada | Marcaje cercano |
| **W** | **Pase Filtrado al Espacio** en profundidad | Presión hacia adelante |
| **A** | **Disparo al Arco** (mantener para cargar barra de potencia) | Entrada deslizante agresiva |
| **D** | Centro / Pase largo colgado | **Presión / Entrada limpia** al balón |

---

## 🛠️ Requisitos y Compilación

El proyecto compila con dos toolchains independientes:

- **Windows sin SDK**: `csc.exe` del .NET Framework 4.x (viene con Windows). Es lo que usa `jugar.bat`.
- **Linux / macOS / WSL**: el SDK de .NET 8 con el proyecto `PES2017.csproj`. Es lo que usa `jugar.sh`.

Ninguna de las dos rutas necesita Node.js ni paquetes NuGet.

### Opción 1: Ejecución Rápida
Haz doble clic en el archivo:
```cmd
jugar.bat
```
El script compilará automáticamente los archivos `.cs` con `csc.exe` y lanzará el juego.

### Opción 2: Compilación Manual desde Consola (CMD o PowerShell)
```cmd
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:PES2017.exe *.cs
PES2017.exe
```

### Opción 3: Diagnóstico Automatizado
Para ejecutar la suite de verificación integrada de 7 subsistemas:
```cmd
PES2017.exe --verify
```

### Opción 4: Linux / macOS / WSL (SDK de .NET 8)
```bash
./jugar.sh
```
El script ejecuta `dotnet run --project PES2017.csproj -c Release`.

Requisitos:

- **.NET SDK 8** o superior (`https://dotnet.microsoft.com/download`).
- Un terminal de **al menos 120x40 caracteres**. En una ventana pequeña el juego avisa al arrancar y espera a que pulses Enter.
- Si quieres movimiento fluido al mantener una flecha, ajusta la repetición del teclado (X11):
  ```bash
  xset r rate 200 40
  ```
  El juego ya lleva un gestor de *tecla mantenida* que cubre el retardo del autorepeat, pero con valores por defecto (~500 ms) el primer tramo se nota.

En Windows también puedes usar este mismo proyecto con `dotnet run -c Release` dentro de Windows Terminal; el resultado es idéntico al de `jugar.bat`.

---

## 📁 Estructura del Código

```
PES2017_CMD/
├── AIController.cs      # Steering ponderado, FSM de 7 estados, anticipación y coordinación
├── Ball.cs              # Física del balón, compresión vertical, fricción progresiva y predicción
├── Difficulty.cs        # Perfiles de dificultad (Fácil, Normal, Difícil, Leyenda)
├── Field.cs             # Geometría del campo 120x40, límites, líneas y porterías
├── GameEngine.cs        # Game loop 30 FPS, doble búfer, HUD, radar, menú ASCII y eventos
├── PenaltyShootout.cs   # Tanda de penales interactiva con estiradas de arquero
├── Player.cs            # Entidad jugador, roles (GK, DEF, FWD), física WASD y stamina
├── Program.cs           # Punto de entrada, configuración de consola UTF-8 y diagnóstico
├── TeamData.cs          # Alineaciones, colores de equipaciones y estadísticas de plantillas
├── Terminal.cs          # Render ANSI 256 colores, paleta xterm e input multiplataforma
├── jugar.bat            # Lanzador y compilador rápido en un clic (Windows)
├── jugar.sh             # Lanzador para Linux / macOS / WSL (dotnet run)
├── PES2017.csproj       # Proyecto .NET 8 (net8.0) para `dotnet run`
└── _tests/              # Suite de pruebas headless de regresión (142 tests automatizados)
```

---

## 🏆 Créditos y Licencia
Desarrollado como homenaje retro en consola a la experiencia táctica de **Pro Evolution Soccer 2017**.  
Distribuido bajo licencia MIT.
