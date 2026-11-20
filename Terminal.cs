using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PES2017_CMD
{
    // =========================================================================
    // PALETA EXTENDIDA (256 colores ANSI / xterm)
    //
    // El juego dibuja con ConsoleColor (16 colores). Para poder pintar de
    // verdad (cesped con franjas, colores suaves) traducimos cada ConsoleColor
    // al cubo 6x6x6 de la paleta ANSI (indices 16..231), que los terminales
    // modernos (Windows Terminal, iTerm2, kitty, alacritty, GNOME Terminal...)
    // interpretan igual en Windows, Linux y macOS.
    //
    // El cubo es: indice = 16 + 36*r + 6*g + b, con r,g,b en {0,1,2,3,4,5}
    // mapeando a {0x00, 0x5f, 0x87, 0xaf, 0xd7, 0xff}.
    // =========================================================================
    public static class Palette
    {
        // Cesped: dos verdes oscuros del cubo (10 columnas cada uno).
        public const int GrassA = 28;   // #008700 (franja base, era DarkGreen)
        public const int GrassB = 22;   // #005f00 (franja alterna)
        public const int GrassDot = 34; // #00af00 (textura suave del '·')

        public static int FromConsoleColor(ConsoleColor c)
        {
            switch (c)
            {
                case ConsoleColor.Black: return 16;        // #000000
                case ConsoleColor.DarkBlue: return 18;     // #000087
                case ConsoleColor.DarkGreen: return GrassA;
                case ConsoleColor.DarkCyan: return 30;     // #008787
                case ConsoleColor.DarkRed: return 88;      // #870000
                case ConsoleColor.DarkMagenta: return 90;  // #870087
                case ConsoleColor.DarkYellow: return 100;  // #878700
                case ConsoleColor.Gray: return 145;        // #afafaf
                case ConsoleColor.DarkGray: return 102;    // #878787
                case ConsoleColor.Blue: return 21;         // #0000ff
                case ConsoleColor.Green: return 46;        // #00ff00
                case ConsoleColor.Cyan: return 51;         // #00ffff
                case ConsoleColor.Red: return 196;         // #ff0000
                case ConsoleColor.Magenta: return 201;     // #ff00ff
                case ConsoleColor.Yellow: return 226;      // #ffff00
                case ConsoleColor.White: return 231;       // #ffffff
                default: return 231;
            }
        }

        /// <summary>
        /// Vuelta atras: indice ANSI -> ConsoleColor. Solo hace falta para el
        /// render de respaldo en consolas de Windows sin soporte ANSI.
        /// </summary>
        public static ConsoleColor ToConsoleColor(int index)
        {
            switch (index)
            {
                case 16: return ConsoleColor.Black;
                case 18: return ConsoleColor.DarkBlue;
                case 28: return ConsoleColor.DarkGreen;
                case 22: return ConsoleColor.DarkGreen;   // franja clara del cesped
                case 30: return ConsoleColor.DarkCyan;
                case 88: return ConsoleColor.DarkRed;
                case 90: return ConsoleColor.DarkMagenta;
                case 100: return ConsoleColor.DarkYellow;
                case 145: return ConsoleColor.Gray;
                case 102: return ConsoleColor.DarkGray;
                case 21: return ConsoleColor.Blue;
                case 46: return ConsoleColor.Green;
                case 34: return ConsoleColor.Green;       // textura suave del cesped
                case 51: return ConsoleColor.Cyan;
                case 196: return ConsoleColor.Red;
                case 201: return ConsoleColor.Magenta;
                case 226: return ConsoleColor.Yellow;
                default: return ConsoleColor.White;
            }
        }
    }

    // =========================================================================
    // TERMINAL: render ANSI diferencial, multiplataforma.
    //
    // Sustituye Console.SetCursorPosition + ForegroundColor + BackgroundColor
    // por secuencias ANSI escritas de golpe (una sola escritura por frame).
    // Funciona en Windows 10+ (consola con VT y Windows Terminal), Linux y
    // macOS, sin ninguna dependencia externa.
    // =========================================================================
    public static class Terminal
    {
        private const string ESC = "\u001B";

        private static Stream _out;
        private static readonly StringBuilder _sb = new StringBuilder(32768);
        private static char[] _chars = new char[32768];
        private static byte[] _bytes = new byte[65536];

        private static bool _initialized;
        private static bool _altScreen;

        // Permite desactivar la pantalla alternativa (util para depurar
        // capturando la salida). Tambien por variable de entorno.
        public static bool UseAltScreen = true;

        /// <summary>
        /// True si el terminal interpreta secuencias ANSI. En Linux/macOS es
        /// siempre cierto; en Windows depende de que se pueda activar el modo
        /// VT (Windows 10+). Si no, GameEngine.Present() usa el render clasico.
        /// </summary>
        public static bool SupportsAnsi { get; private set; }

        public static bool IsWindows
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        // --- Win32: activar el procesado de secuencias VT en la consola ---
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll")]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out int lpMode);

        [DllImport("kernel32.dll")]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, int dwMode);

        private const int STD_OUTPUT_HANDLE = -11;
        private const int ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

        private static bool EnableAnsi()
        {
            if (!IsWindows) return true;

            try
            {
                IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
                if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return false;

                int mode;
                if (!GetConsoleMode(handle, out mode)) return false;
                if ((mode & ENABLE_VIRTUAL_TERMINAL_PROCESSING) != 0) return true;

                return SetConsoleMode(handle, mode | ENABLE_VIRTUAL_TERMINAL_PROCESSING);
            }
            catch
            {
                return false;
            }
        }

        public static void Initialize()
        {
            if (_initialized) return;

            try { Console.OutputEncoding = Encoding.UTF8; } catch { }

            SupportsAnsi = EnableAnsi();

            if (!SupportsAnsi)
            {
                // Consola antigua sin VT: se queda el render clasico.
                try { Console.CursorVisible = false; } catch { }
                _initialized = true;
                return;
            }

            try { Console.CursorVisible = false; } catch { }

            _altScreen = UseAltScreen;
            if (Environment.GetEnvironmentVariable("PES_NO_ALTSCREEN") == "1") _altScreen = false;

            try { _out = Console.OpenStandardOutput(); } catch { _out = null; }

            _sb.Length = 0;
            _sb.Append(ESC).Append("[?25l");              // ocultar cursor
            if (_altScreen) _sb.Append(ESC).Append("[?1049h"); // pantalla alternativa
            _sb.Append(ESC).Append("[0m");
            _sb.Append(ESC).Append("[2J");                 // limpiar
            _sb.Append(ESC).Append("[H");
            Flush();

            _initialized = true;
        }

        public static void Shutdown()
        {
            if (!_initialized) return;

            if (!SupportsAnsi)
            {
                try { Console.CursorVisible = true; } catch { }
                try { Console.ResetColor(); } catch { }
                _initialized = false;
                return;
            }

            _sb.Length = 0;
            _sb.Append(ESC).Append("[0m");
            _sb.Append(ESC).Append("[?25h");               // mostrar cursor
            if (_altScreen) _sb.Append(ESC).Append("[?1049l");
            Flush();

            _initialized = false;
        }

        /// <summary>
        /// Envia al terminal solo las celdas que cambiaron desde el frame anterior.
        /// Misma logica de diff que tenia GameEngine.Present(), pero escribiendo
        /// secuencias ANSI en vez de llamar a la API de Console por cada tramo.
        /// </summary>
        public static void Present(char[,] cur, int[,] fg, int[,] bg,
                                   char[,] prev, int[,] prevFg, int[,] prevBg,
                                   int width, int height)
        {
            if (!_initialized) Initialize();
            if (!SupportsAnsi) return;

            BuildFrame(cur, fg, bg, prev, prevFg, prevBg, width, height);
            Flush();
        }

        /// <summary>
        /// Igual que Present() pero devuelve el texto ANSI en lugar de
        /// escribirlo. Se usa en las pruebas automaticas para validar el
        /// formato sin ensuciar la salida.
        /// </summary>
        public static string RenderToString(char[,] cur, int[,] fg, int[,] bg,
                                            char[,] prev, int[,] prevFg, int[,] prevBg,
                                            int width, int height)
        {
            _sb.Length = 0;
            BuildFrame(cur, fg, bg, prev, prevFg, prevBg, width, height);

            string result = _sb.ToString();
            _sb.Length = 0;
            return result;
        }

        private static void BuildFrame(char[,] cur, int[,] fg, int[,] bg,
                                       char[,] prev, int[,] prevFg, int[,] prevBg,
                                       int width, int height)
        {
            // Estado de color conocido al inicio de cada frame.
            _sb.Append(ESC).Append("[0m");

            int lastFg = -1;
            int lastBg = -1;

            for (int y = 0; y < height; y++)
            {
                int x = 0;
                while (x < width)
                {
                    if (!Changed(cur, fg, bg, prev, prevFg, prevBg, x, y))
                    {
                        x++;
                        continue;
                    }

                    int startX = x;
                    int cellFg = MapFg(fg[x, y], x, y);
                    int cellBg = MapBg(bg[x, y], x, y);

                    // Agrupa el tramo contiguo con el mismo color efectivo:
                    // asi un frame normal son ~20 escrituras y no 4800.
                    while (x < width &&
                           Changed(cur, fg, bg, prev, prevFg, prevBg, x, y) &&
                           MapFg(fg[x, y], x, y) == cellFg &&
                           MapBg(bg[x, y], x, y) == cellBg)
                    {
                        prev[x, y] = cur[x, y];
                        prevFg[x, y] = fg[x, y];
                        prevBg[x, y] = bg[x, y];
                        x++;
                    }

                    _sb.Append(ESC).Append('[')
                       .Append(y + 1).Append(';').Append(startX + 1).Append('H');

                    if (cellFg != lastFg || cellBg != lastBg)
                    {
                        _sb.Append(ESC).Append("[38;5;").Append(cellFg)
                           .Append(";48;5;").Append(cellBg).Append('m');
                        lastFg = cellFg;
                        lastBg = cellBg;
                    }

                    for (int i = startX; i < x; i++)
                    {
                        _sb.Append(cur[i, y]);
                    }
                }
            }
        }

        private static bool Changed(char[,] cur, int[,] fg, int[,] bg,
                                    char[,] prev, int[,] prevFg, int[,] prevBg,
                                    int x, int y)
        {
            return cur[x, y] != prev[x, y] || fg[x, y] != prevFg[x, y] || bg[x, y] != prevBg[x, y];
        }

        private static bool OnPitch(int x, int y)
        {
            return x >= Field.LeftGoalLine && x <= Field.RightGoalLine &&
                   y >= Field.TopTouchline && y <= Field.BottomTouchline;
        }

        /// <summary>
        /// Franjas de cesped reales: el fondo DarkGreen del campo alterna cada
        /// 10 columnas entre dos verdes. Se hace en el render, asi que las
        /// lineas, el circulo central y los postes (que comparten ese fondo)
        /// quedan perfectamente integrados, sin costuras.
        /// </summary>
        private static int MapBg(int index, int x, int y)
        {
            if (index == Palette.GrassA && OnPitch(x, y))
            {
                bool alternate = (((x - Field.LeftGoalLine) / 10) % 2) == 1;
                return alternate ? Palette.GrassB : Palette.GrassA;
            }
            return index;
        }

        /// <summary>
        /// El '·' de textura del cesped usa ConsoleColor.Green (#00ff00), que en
        /// 256 colores resulta fluorescente. Dentro del campo se baja a un verde
        /// suave; fuera del campo (HUD, carteles) se mantiene igual.
        /// </summary>
        private static int MapFg(int index, int x, int y)
        {
            if (index == 46 && OnPitch(x, y)) return Palette.GrassDot;
            return index;
        }

        private static void Flush()
        {
            int length = _sb.Length;
            if (length == 0) return;

            if (length > _chars.Length) _chars = new char[length * 2];
            _sb.CopyTo(0, _chars, 0, length);
            _sb.Length = 0;

            int max = Encoding.UTF8.GetMaxByteCount(length);
            if (_bytes.Length < max) _bytes = new byte[max];

            int count = Encoding.UTF8.GetBytes(_chars, 0, length, _bytes, 0);

            try
            {
                if (_out == null)
                {
                    Console.Write(new string(_chars, 0, length));
                    return;
                }
                _out.Write(_bytes, 0, count);
                _out.Flush();
            }
            catch
            {
                // Terminal cerrado o salida redirigida: no es fatal.
            }
        }
    }

    // =========================================================================
    // ENTRADA DE TECLADO MULTIPLATAFORMA
    //
    // En Windows usamos GetAsyncKeyState, que informa del estado REAL de la
    // tecla (incluye soltar), igual que antes.
    //
    // En Linux/macOS los terminales clasicos NO avisan de "tecla soltada":
    // mandan autorepeticion. Por eso mantenemos una ventana de "tecla
    // mantenida" que se refresca con cada repeticion. Con el retardo de
    // repeticion por defecto (~500 ms) el primer tramo se nota; se puede
    // ajustar con:  xset r rate 200 40   (X11)
    // =========================================================================
    public static class TerminalInput
    {
        public static bool Up, Down, Left, Right;
        public static bool Q, W, E, A, S, D, R;
        public static bool Esc, Tab, Enter, Space;

        // Indices internos de cada tecla
        private const int K_UP = 0, K_DOWN = 1, K_LEFT = 2, K_RIGHT = 3;
        private const int K_Q = 4, K_W = 5, K_E = 6, K_A = 7, K_S = 8, K_D = 9;
        private const int K_R = 10, K_ESC = 11, K_TAB = 12, K_ENTER = 13, K_SPACE = 14;
        private const int KEY_COUNT = 15;

        private const int MoveHoldMs = 250;    // movimiento: respuesta rapida
        private const int ActionHoldMs = 700;  // acciones: cubre el retardo de autorepeticion

        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private static readonly long[] heldUntil = new long[KEY_COUNT];

        private static bool winApiOk = true;

        // --- Win32 ---------------------------------------------------------
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private const int VK_TAB = 0x09;
        private const int VK_RETURN = 0x0D;
        private const int VK_SPACE = 0x20;
        private const int VK_LEFT = 0x25;
        private const int VK_UP = 0x26;
        private const int VK_RIGHT = 0x27;
        private const int VK_DOWN = 0x28;
        private const int VK_ESCAPE = 0x1B;
        private const int VK_KEY_Q = 0x51;
        private const int VK_KEY_W = 0x57;
        private const int VK_KEY_E = 0x45;
        private const int VK_KEY_A = 0x41;
        private const int VK_KEY_S = 0x53;
        private const int VK_KEY_D = 0x44;
        private const int VK_KEY_R = 0x52;

        public static void Poll()
        {
            Clear();

            if (TryWindows()) return;
            PollPortable();
        }

        private static void Clear()
        {
            Up = false; Down = false; Left = false; Right = false;
            Q = false; W = false; E = false; A = false; S = false; D = false; R = false;
            Esc = false; Tab = false; Enter = false; Space = false;
        }

        private static bool TryWindows()
        {
            if (!winApiOk) return false;

            try
            {
                Up = Down_(GetAsyncKeyState(VK_UP));
                Down = Down_(GetAsyncKeyState(VK_DOWN));
                Left = Down_(GetAsyncKeyState(VK_LEFT));
                Right = Down_(GetAsyncKeyState(VK_RIGHT));
                Q = Down_(GetAsyncKeyState(VK_KEY_Q));
                W = Down_(GetAsyncKeyState(VK_KEY_W));
                E = Down_(GetAsyncKeyState(VK_KEY_E));
                A = Down_(GetAsyncKeyState(VK_KEY_A));
                S = Down_(GetAsyncKeyState(VK_KEY_S));
                D = Down_(GetAsyncKeyState(VK_KEY_D));
                R = Down_(GetAsyncKeyState(VK_KEY_R));
                Esc = Down_(GetAsyncKeyState(VK_ESCAPE));
                Tab = Down_(GetAsyncKeyState(VK_TAB));
                Enter = Down_(GetAsyncKeyState(VK_RETURN));
                Space = Down_(GetAsyncKeyState(VK_SPACE));
                return true;
            }
            catch
            {
                // Fuera de Windows el P/Invoke no existe. Se cachea el fallo
                // para no lanzar 15 excepciones por frame.
                winApiOk = false;
                return false;
            }
        }

        private static bool Down_(short state)
        {
            return (state & 0x8000) != 0;
        }

        private static void PollPortable()
        {
            try
            {
                while (Console.KeyAvailable)
                {
                    ConsoleKeyInfo key = Console.ReadKey(true);
                    long now = clock.ElapsedMilliseconds;

                    switch (key.Key)
                    {
                        case ConsoleKey.UpArrow: heldUntil[K_UP] = now + MoveHoldMs; break;
                        case ConsoleKey.DownArrow: heldUntil[K_DOWN] = now + MoveHoldMs; break;
                        case ConsoleKey.LeftArrow: heldUntil[K_LEFT] = now + MoveHoldMs; break;
                        case ConsoleKey.RightArrow: heldUntil[K_RIGHT] = now + MoveHoldMs; break;

                        case ConsoleKey.Q: heldUntil[K_Q] = now + ActionHoldMs; break;
                        case ConsoleKey.W: heldUntil[K_W] = now + ActionHoldMs; break;
                        case ConsoleKey.E: heldUntil[K_E] = now + ActionHoldMs; break;
                        case ConsoleKey.A: heldUntil[K_A] = now + ActionHoldMs; break;
                        case ConsoleKey.S: heldUntil[K_S] = now + ActionHoldMs; break;
                        case ConsoleKey.D: heldUntil[K_D] = now + ActionHoldMs; break;
                        case ConsoleKey.R: heldUntil[K_R] = now + ActionHoldMs; break;
                        case ConsoleKey.Escape: heldUntil[K_ESC] = now + ActionHoldMs; break;
                        case ConsoleKey.Tab: heldUntil[K_TAB] = now + ActionHoldMs; break;
                        case ConsoleKey.Enter: heldUntil[K_ENTER] = now + ActionHoldMs; break;
                        case ConsoleKey.Spacebar: heldUntil[K_SPACE] = now + ActionHoldMs; break;
                    }
                }
            }
            catch
            {
                // stdin redirigido o sin consola interactiva: sin teclado.
            }

            long t = clock.ElapsedMilliseconds;
            Up = t < heldUntil[K_UP];
            Down = t < heldUntil[K_DOWN];
            Left = t < heldUntil[K_LEFT];
            Right = t < heldUntil[K_RIGHT];
            Q = t < heldUntil[K_Q];
            W = t < heldUntil[K_W];
            E = t < heldUntil[K_E];
            A = t < heldUntil[K_A];
            S = t < heldUntil[K_S];
            D = t < heldUntil[K_D];
            R = t < heldUntil[K_R];
            Esc = t < heldUntil[K_ESC];
            Tab = t < heldUntil[K_TAB];
            Enter = t < heldUntil[K_ENTER];
            Space = t < heldUntil[K_SPACE];
        }
    }
}
