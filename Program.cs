using System;
using System.Text;

namespace PES2017_CMD
{
    class Program
    {
        static void Main(string[] args)
        {
            // Configure UTF-8 encoding for Unicode pitch lines and box characters
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch { }

            // Set Window Title (no soportado en todos los terminales Unix)
            try
            {
                Console.Title = "PES 2017 CMD - KONAMI Soccer Experience";
            }
            catch { }

            // Window Dimensions: 120 width x 40 height
            const int targetWidth = 120;
            const int targetHeight = 40;

            if (Terminal.IsWindows)
            {
                try
                {
                    // Ensure target does not exceed physical monitor limits
                    int safeWidth = Math.Min(targetWidth, Console.LargestWindowWidth);
                    int safeHeight = Math.Min(targetHeight, Console.LargestWindowHeight);

                    // Set buffer first if enlarging, or window first if shrinking
                    if (Console.BufferWidth < safeWidth || Console.BufferHeight < safeHeight)
                    {
                        Console.SetBufferSize(Math.Max(Console.BufferWidth, safeWidth), Math.Max(Console.BufferHeight, safeHeight));
                    }
                    Console.SetWindowSize(safeWidth, safeHeight);
                    Console.SetBufferSize(safeWidth, safeHeight);
                }
                catch
                {
                    // Fallback gracefully in restricted terminal environments (e.g. Windows Terminal default)
                }
            }
            else
            {
                // En Linux/macOS no se puede redimensionar la ventana desde el
                // proceso: se avisa si el terminal es demasiado pequeno.
                try
                {
                    if (Console.WindowWidth < targetWidth || Console.WindowHeight < targetHeight)
                    {
                        Console.WriteLine("Aviso: el juego necesita un terminal de al menos "
                            + targetWidth + "x" + targetHeight + " caracteres.");
                        Console.WriteLine("Tamano actual: " + Console.WindowWidth + "x" + Console.WindowHeight + ".");
                        Console.WriteLine("Reduce el tamano de fuente o maximiza la ventana. Pulsa Enter para continuar...");
                        Console.ReadLine();
                    }
                }
                catch { }
            }

            // Check for diagnostic / verification flag
            if (args.Length > 0 && (args[0] == "--test" || args[0] == "--verify" || args[0] == "-t" || args[0] == "/test"))
            {
                try
                {
                    GameEngine testEngine = new GameEngine();
                    string testLog;
                    bool success = testEngine.RunVerificationDiagnostic(out testLog);
                    Console.WriteLine(testLog);
                    Environment.Exit(success ? 0 : 1);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error en test de diagnostico: " + ex.ToString());
                    Environment.Exit(1);
                }
                return;
            }

            // Start Game Engine
            try
            {
                Terminal.Initialize();
                GameEngine engine = new GameEngine();
                engine.Run();
            }
            catch (Exception ex)
            {
                // Esta ruta puede ejecutarse sin consola real (salida redirigida,
                // servicio, etc.). Console.Clear() lanza IOException en ese caso,
                // y una excepcion no controlada taparia el error real del juego.
                try
                {
                    Terminal.Shutdown();
                    Console.ResetColor();
                    Console.Clear();
                    Console.WriteLine("Error al ejecutar PES 2017 CMD: " + ex.Message);
                }
                catch
                {
                    try { Console.WriteLine("Error al ejecutar PES 2017 CMD: " + ex.Message); }
                    catch { }
                }
            }
            finally
            {
                // Restore terminal state upon exit
                try
                {
                    Terminal.Shutdown();
                }
                catch { }

                try
                {
                    Console.CursorVisible = true;
                    Console.ResetColor();
                    Console.Clear();
                    Console.WriteLine("Gracias por jugar PES 2017 CMD!");
                }
                catch { }
            }
        }
    }
}
