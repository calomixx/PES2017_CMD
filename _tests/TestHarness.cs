using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;

// ============================================================================
//  Harness de pruebas INDEPENDIENTE para PES 2017 CMD.
//  No reutiliza el diagnostico interno del juego (RunVerificationDiagnostic),
//  que es auto-reportado. Aqui se ejercita el motor real via Reflection,
//  de forma headless (sin depender de teclado fisico).
//  COMPATIBLE CON C# 5 (csc del Framework .NET 4.x).
// ============================================================================
namespace PES2017_CMD
{
    public class TestHarness
    {
        static BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static Type tEngine, tBall, tPlayer, tAI, tPenalty, tField, tPeriod, tMode;

        // ---------- helpers de reflect ----------
        // Nota: gran parte del codigo del juego usa auto-properties (X, Vx, Phase...).
        // El campo real se llama <X>k__BackingField, asi que hay que buscar la PROPIEDAD.
        static object GetField(object o, string name)
        {
            Type t = o.GetType();
            FieldInfo f = t.GetField(name, BF);
            if (f != null) return f.GetValue(o);
            PropertyInfo p = t.GetProperty(name, BF);
            if (p != null) return p.GetValue(o, null);
            throw new Exception("No existe el campo ni la propiedad '" + name + "' en " + t.Name);
        }
        static void SetField(object o, string name, object v)
        {
            Type t = o.GetType();
            FieldInfo f = t.GetField(name, BF);
            if (f != null) { f.SetValue(o, v); return; }
            PropertyInfo p = t.GetProperty(name, BF);
            if (p != null) { p.SetValue(o, v, null); return; }
            throw new Exception("No existe el campo ni la propiedad '" + name + "' en " + t.Name);
        }
        static MethodInfo FindMethod(Type t, string name, int argCount)
        {
            MethodInfo best = null;
            foreach (MethodInfo cand in t.GetMethods(BF))
            {
                if (cand.Name != name) continue;
                if (cand.GetParameters().Length != argCount) continue;
                if (best == null) best = cand;
            }
            return best;
        }
        static object Call(object o, string name, params object[] args)
        {
            MethodInfo m = FindMethod(o.GetType(), name, args.Length);
            if (m == null) throw new Exception("No existe el metodo '" + name + "' con " + args.Length + " parametro(s) en " + o.GetType().Name);
            try { return m.Invoke(o, args); }
            catch (TargetInvocationException tie)
            {
                Exception ie = tie.InnerException;
                throw new Exception(ie.GetType().Name + ": " + ie.Message, ie);
            }
        }
        // Para metodos con parametros out: se pasan en un array y se devuelven actualizados.
        static object CallOut(object o, string name, object[] args)
        {
            MethodInfo m = FindMethod(o.GetType(), name, args.Length);
            if (m == null) throw new Exception("No existe el metodo '" + name + "' con " + args.Length + " parametro(s) en " + o.GetType().Name);
            object[] invokeArgs = (object[])args.Clone();
            object result;
            try { result = m.Invoke(o, invokeArgs); }
            catch (TargetInvocationException tie)
            {
                Exception ie = tie.InnerException;
                throw new Exception(ie.GetType().Name + ": " + ie.Message, ie);
            }
            for (int i = 0; i < args.Length; i++) args[i] = invokeArgs[i];
            return result;
        }
        static object NewEngine() { return Activator.CreateInstance(tEngine); }

        // Motor con IA determinista (semilla): permite reproducir un fallo exacto.
        static object NewSeededEngine(int seed)
        {
            object eng = Activator.CreateInstance(tEngine);
            SetField(eng, "aiController", Activator.CreateInstance(tAI, new object[] { seed }));
            return eng;
        }
        static bool IsFinite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
        static object[] BlueOf(object e) { return (object[])GetField(e, "blueTeam"); }
        static object[] RedOf(object e) { return (object[])GetField(e, "redTeam"); }
        static object BallOf(object e) { return GetField(e, "ball"); }
        static int Score(object e, string w) { return (int)GetField(e, w); }
        static string Period(object e) { return GetField(e, "currentPeriod").ToString(); }
        static string MState(object e) { return GetField(e, "state").ToString(); }
        static float BallSpeed(object ball) { return (float)Call(ball, "GetSpeed"); }

        // ---------- reporte ----------
        static int pass = 0, fail = 0;
        static List<string> failures = new List<string>();
        static List<string> notes = new List<string>();

        static void Check(string test, bool cond, string detail)
        {
            if (cond) { pass++; Console.WriteLine("  [OK]   " + test + " -> " + detail); }
            else
            {
                fail++; failures.Add(test + " :: " + detail);
                Console.WriteLine("  [FAIL] " + test + " -> " + detail);
            }
        }
        static void Note(string s) { notes.Add(s); Console.WriteLine("  [INFO] " + s); }
        static void Section(string s)
        {
            Console.WriteLine();
            Console.WriteLine("================================================================================");
            Console.WriteLine("  " + s);
            Console.WriteLine("================================================================================");
        }

        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            Section("PES 2017 CMD - HARNESS DE PRUEBAS INDEPENDIENTE");
            Console.WriteLine("Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Console.WriteLine("Ensamblado: " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version);

            tEngine = typeof(GameEngine);
            tBall = typeof(Ball);
            tPlayer = typeof(Player);
            tAI = typeof(AIController);
            tPenalty = typeof(PenaltyShootout);
            tField = typeof(Field);
            tPeriod = typeof(MatchPeriod);
            tMode = typeof(GameModeState);

            Check("T00.a Tipos del juego localizados", true, "GameEngine/Ball/Player/AIController/PenaltyShootout/Field OK");

            try
            {
                TestMenuBoundaries();
                TestFieldGeometry();
                TestBallPhysics();
                TestPlayerBounds();
                TestDifficultyProfiles();
                TestDifficultyWiring();
                TestFullMatches();
                TestGameplayAnalytics();
                TestPossessionInvariant();
                TestGoalkeeperWall();
                TestShotAccuracy();
                TestDeadlockDetection();
                TestFatigueAndSpin();
                TestGoalkeeperDoesNotShoot();
                TestCurvedShot();
                TestCornerKicks();
                TestAutoSwitch();
                TestBallStuckTrace();
                TestGoalScoring();
                TestPenaltyShootout();
                TestFuzzInput();
                TestPerformance();
                TestTerminalRenderer();
            }
            catch (Exception ex)
            {
                fail++;
                failures.Add("EXCEPCION NO CONTROLADA :: " + ex);
                Console.WriteLine("  [FAIL] EXCEPCION NO CONTROLADA: " + ex);
            }

            Section("RESUMEN");
            Console.WriteLine("Pruebas superadas : " + pass);
            Console.WriteLine("Pruebas fallidas   : " + fail);
            if (notes.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Observaciones:");
                foreach (string n in notes) Console.WriteLine("  - " + n);
            }
            if (failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("FALLOS DETALLADOS:");
                foreach (string f in failures) Console.WriteLine("  * " + f);
            }
            Console.WriteLine();
            Console.WriteLine("================================================================================");
            Console.WriteLine(fail == 0 ? "RESULTADO GLOBAL: PASS (" + pass + "/" + (pass + fail) + ")" : "RESULTADO GLOBAL: FAIL (" + fail + " fallo(s) de " + (pass + fail) + ")");
            Console.WriteLine("================================================================================");
            return fail == 0 ? 0 : 1;
        }

        // =====================================================================
        static void TestMenuBoundaries()
        {
            Section("T01  Limites del menu: indexacion de arrays y wrap-around");
            try
            {
                object eng = NewEngine();
                int teamCount = ((Array)GetField(eng, "availableTeams")).Length;

                for (int d = 0; d < 4; d++)
                {
                    SetField(eng, "selectedDifficultyIndex", d);
                    SetField(eng, "selectedDurationIndex", d % 3);
                    SetField(eng, "menuActiveRow", 2);
                    Call(eng, "RenderMainMenu");
                }
                Check("T01.a RenderMainMenu con 4 niveles de dificultad", true, "indices 0..3 sin excepcion");

                for (int d = 0; d < 4; d++)
                {
                    SetField(eng, "selectedDifficultyIndex", (d - 1 + 4) % 4); Call(eng, "RenderMainMenu");
                    SetField(eng, "selectedDifficultyIndex", (d + 1) % 4); Call(eng, "RenderMainMenu");
                }
                Check("T01.b Wrap-around de dificultad", true, "(i-1+4)%4 y (i+1)%4 sobre 4 niveles");

                for (int i = 0; i < teamCount; i++)
                {
                    SetField(eng, "selectedHomeIndex", (i - 1 + teamCount) % teamCount); Call(eng, "RenderMainMenu");
                    SetField(eng, "selectedAwayIndex", (i + 1) % teamCount); Call(eng, "RenderMainMenu");
                }
                Check("T01.c Wrap-around de equipos", true, teamCount + " equipos, indices validos");

                // El HUD tambien indexa diffLabels por la dificultad -> debe aguantar los 4
                SetField(eng, "selectedHomeIndex", 0); SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 3); SetField(eng, "selectedDurationIndex", 0);
                Call(eng, "StartMatch");
                for (int d = 0; d < 4; d++)
                {
                    SetField(eng, "selectedDifficultyIndex", d);
                    Call(eng, "RenderFrame");
                }
                Check("T01.d HUD con las 4 dificultades", true, "RenderFrame OK en dif=0..3");
            }
            catch (Exception ex)
            {
                Check("T01 Menú", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestFieldGeometry()
        {
            Section("T02  Geometria de la cancha y reglas de frontera");
            try
            {
                object field = Activator.CreateInstance(tField);
                object[] a1 = new object[] { 111f, 20f, 0 };
                bool goal = (bool)CallOut(field, "CheckGoal", a1);
                Check("T02.a Gol detectado en porteria derecha", goal, "CheckGoal(111,20)=" + goal + " lado=" + a1[2]);

                object[] a2 = new object[] { 111f, 35f, 0 };
                bool goal2 = (bool)CallOut(field, "CheckGoal", a2);
                Check("T02.b No hay gol fuera del arco", !goal2, "CheckGoal(111,35)=" + goal2);

                object[] a3 = new object[] { 60f, 20f, 0 };
                bool goal3 = (bool)CallOut(field, "CheckGoal", a3);
                Check("T02.c No hay gol en el centro", !goal3, "CheckGoal(60,20)=" + goal3);

                object[] a4 = new object[] { 9f, 20f, 0 };
                bool goal4 = (bool)CallOut(field, "CheckGoal", a4);
                Check("T02.d Gol en porteria izquierda", goal4, "CheckGoal(9,20)=" + goal4 + " lado=" + a4[2]);

                bool touch = (bool)Call(field, "CheckTouchlineOut", 60f, 2f);
                Check("T02.e Salida por banda superior detectada", touch, "CheckTouchlineOut(60,2)=" + touch);

                bool touch2 = (bool)Call(field, "CheckTouchlineOut", 60f, 20f);
                Check("T02.f En el centro no hay salida de banda", !touch2, "CheckTouchlineOut(60,20)=" + touch2);

                object[] a5 = new object[] { 113f, 30f, 0 };
                bool gl = (bool)CallOut(field, "CheckGoalLineOut", a5);
                Check("T02.g Salida por linea de fondo detectada (fuera del arco)", gl, "CheckGoalLineOut(113,30)=" + gl + " lado=" + a5[2]);

                object[] a6 = new object[] { 113f, 20f, 0 };
                bool gl2 = (bool)CallOut(field, "CheckGoalLineOut", a6);
                Check("T02.h Dentro del arco no es saque de arco", !gl2, "CheckGoalLineOut(113,20)=" + gl2);
            }
            catch (Exception ex)
            {
                Check("T02 Campo", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestBallPhysics()
        {
            Section("T03  Fisica del balon");
            try
            {
                object ball = Activator.CreateInstance(tBall, new object[] { 60f, 20f });

                Call(ball, "Kick", 1f, 0f, 2.5f);
                float v0 = BallSpeed(ball);
                for (int i = 0; i < 30; i++) Call(ball, "Update");
                float v1 = BallSpeed(ball);
                Check("T03.a Rozamiento reduce la velocidad", v1 < v0, string.Format("v0={0:F3} -> v1={1:F3}", v0, v1));

                for (int i = 0; i < 600; i++) Call(ball, "Update");
                float v2 = BallSpeed(ball);
                Check("T03.b El balon termina detenido", v2 < 0.01f, "v final = " + v2.ToString("F5"));

                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 0f, 0f, 2f);
                float vx = (float)GetField(ball, "Vx");
                Check("T03.c Kick degenerado (0,0) no genera NaN", IsFinite(vx), "Vx = " + vx);

                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 1f, 0f, 2.4f);
                object[] pr = new object[] { 20, 0f, 0f };
                CallOut(ball, "PredictPosition", pr);
                float fx = (float)pr[1], fy = (float)pr[2];
                for (int i = 0; i < 20; i++) Call(ball, "Update");
                float realX = (float)GetField(ball, "X");
                float err = Math.Abs(fx - realX);
                Check("T03.d PredictPosition coincide con la simulacion real", err < 0.4f,
                    string.Format("predicho={0:F3} real={1:F3} error={2:F4}", fx, realX, err));

                // El balon aplica un factor 0.55 en Y (compensacion de aspecto de celda)
                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 1f, 0f, 2f);
                float vxh = (float)GetField(ball, "Vx"), vyh = (float)GetField(ball, "Vy");
                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 0f, 1f, 2f);
                float vxv = (float)GetField(ball, "Vx"), vyv = (float)GetField(ball, "Vy");
                bool aspectOk = Math.Abs(vxh - 2f) < 0.001f && Math.Abs(vyv - 1.1f) < 0.001f
                                && Math.Abs(vxv) < 0.001f && Math.Abs(vyh) < 0.001f;
                Check("T03.e Compensacion de aspecto 0.55 en el eje Y", aspectOk,
                    string.Format("->X: Vx={0:F3} Vy={1:F3} | ->Y: Vx={2:F3} Vy={3:F3} (esperado 1.100)", vxh, vyh, vxv, vyv));
            }
            catch (Exception ex)
            {
                Check("T03 Balon", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestPlayerBounds()
        {
            Section("T04  Limites de jugadores y sistema de resistencia");
            try
            {
                object p = Activator.CreateInstance(tPlayer, new object[] {
                    0, "TEST", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });

                Call(p, "UpdateControlled", false, false, true, false, false);
                float x1 = (float)GetField(p, "X");
                Check("T04.a Movimiento a la izquierda", x1 < 50f, "X = " + x1.ToString("F2"));

                SetField(p, "X", 500f); SetField(p, "Y", -100f);
                Call(p, "ClampToBounds");
                float cx = (float)GetField(p, "X"), cy = (float)GetField(p, "Y");
                Check("T04.b ClampToBounds corrige el campo", cx <= 114f && cx >= 6f && cy >= 4f && cy <= 36f,
                    string.Format("X={0} Y={1}", cx, cy));

                object p2 = Activator.CreateInstance(tPlayer, new object[] {
                    0, "TEST2", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });
                float st0 = (float)GetField(p2, "Stamina");
                for (int i = 0; i < 20; i++) Call(p2, "UpdateControlled", false, false, true, false, true);
                float st1 = (float)GetField(p2, "Stamina");
                Check("T04.c El sprint consume resistencia", st1 < st0, string.Format("stamina {0:F1} -> {1:F1}", st0, st1));

                for (int i = 0; i < 200; i++) Call(p2, "UpdateControlled", false, false, false, false, false);
                float st2 = (float)GetField(p2, "Stamina");
                Check("T04.d La resistencia se regenera", st2 > st1, string.Format("stamina {0:F1} -> {1:F1}", st1, st2));

                // El sprint debe ser mas rapido que caminar
                object p3 = Activator.CreateInstance(tPlayer, new object[] {
                    0, "T3", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });
                object p4 = Activator.CreateInstance(tPlayer, new object[] {
                    0, "T4", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });
                for (int i = 0; i < 10; i++) { Call(p3, "UpdateControlled", false, false, false, true, false); Call(p4, "UpdateControlled", false, false, false, true, true); }
                float d3 = (float)GetField(p3, "X") - 50f;
                float d4 = (float)GetField(p4, "X") - 50f;
                Check("T04.e El sprint recorre mas distancia", d4 > d3, string.Format("andar={0:F2} sprint={1:F2}", d3, d4));
            }
            catch (Exception ex)
            {
                Check("T04 Jugador", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestDifficultyProfiles()
        {
            Section("T05  Sistema de dificultad (DifficultyProfile)");
            try
            {
                Type tProfile = typeof(DifficultyProfile);
                Type tDiff = typeof(GameDifficulty);
                MethodInfo getProfile = tProfile.GetMethod("GetProfile", BindingFlags.Static | BindingFlags.Public);

                string[] names = Enum.GetNames(tDiff);
                Check("T05.a Enum GameDifficulty tiene 4 niveles", names.Length == 4, string.Join(", ", names));

                float prevPress = -1f, prevCover = -1f, prevAware = -1f, prevNoise = float.MaxValue;
                int prevDelay = 999, prevTeam = 999, prevAnti = -1;
                bool mono = true;
                System.Text.StringBuilder detail = new System.Text.StringBuilder();
                for (int i = 0; i < names.Length; i++)
                {
                    object diff = Enum.Parse(tDiff, names[i]);
                    object prof = getProfile.Invoke(null, new object[] { diff, 1.0f });
                    float press = (float)tProfile.GetField("pressAggression").GetValue(prof);
                    float cover = (float)tProfile.GetField("coverQuality").GetValue(prof);
                    float aware = (float)tProfile.GetField("passLaneAwareness").GetValue(prof);
                    float noise = (float)tProfile.GetField("perceptionNoise").GetValue(prof);
                    int delay = (int)tProfile.GetField("reactionDelayFrames").GetValue(prof);
                    int antic = (int)tProfile.GetField("anticipationFrames").GetValue(prof);
                    int team = (int)tProfile.GetField("teamworkUpdateFrames").GetValue(prof);

                    if (press < prevPress - 0.001f) mono = false;
                    if (cover < prevCover - 0.001f) mono = false;
                    if (aware < prevAware - 0.001f) mono = false;
                    if (noise > prevNoise + 0.001f) mono = false;
                    if (delay > prevDelay) mono = false;
                    if (team > prevTeam) mono = false;
                    if (antic < prevAnti) mono = false;

                    detail.AppendFormat("\n         {0,-9} presion={1:F2} cobertura={2:F2} lecturaDePase={3:F2} ruido={4:F2} latencia={5}f anticipacion={6}f teamwork={7}f",
                        names[i], press, cover, aware, noise, delay, antic, team);

                    prevPress = press; prevCover = cover; prevAware = aware; prevNoise = noise;
                    prevDelay = delay; prevTeam = team; prevAnti = antic;
                }
                Check("T05.b Los perfiles escalan monotonicamente", mono, detail.ToString());

                object fac = getProfile.Invoke(null, new object[] { Enum.Parse(tDiff, names[0]), 1.0f });
                object ven = getProfile.Invoke(null, new object[] { Enum.Parse(tDiff, names[0]), 0.88f });
                float p1 = (float)tProfile.GetField("pressAggression").GetValue(fac);
                float p2 = (float)tProfile.GetField("pressAggression").GetValue(ven);
                Check("T05.c aiQuality modula la agresividad", p2 < p1, string.Format("calidad 1.00 -> {0:F3} | calidad 0.88 -> {1:F3}", p1, p2));

                // Lerp
                object lo = getProfile.Invoke(null, new object[] { Enum.Parse(tDiff, names[0]), 1.0f });
                object hi = getProfile.Invoke(null, new object[] { Enum.Parse(tDiff, names[3]), 1.0f });
                object mid = tProfile.GetMethod("Lerp", BindingFlags.Static | BindingFlags.Public)
                    .Invoke(null, new object[] { lo, hi, 0.5f });
                float mp = (float)tProfile.GetField("pressAggression").GetValue(mid);
                float lp = (float)tProfile.GetField("pressAggression").GetValue(lo);
                float hp = (float)tProfile.GetField("pressAggression").GetValue(hi);
                Check("T05.d Lerp interpola correctamente", mp > lp && mp < hp,
                    string.Format("lo={0:F3} lerp(0.5)={1:F3} hi={2:F3}", lp, mp, hp));
            }
            catch (Exception ex)
            {
                Check("T05 Dificultad", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // Verifica que la dificultad ELEGIDA EN EL MENU realmente llegue a la IA.
        static void TestDifficultyWiring()
        {
            Section("T05b Cableado del menu -> AIController (la dificultad elegida aplica)");
            try
            {
                float[] prevPress = new float[4];
                for (int d = 0; d < 4; d++)
                {
                    object eng = NewEngine();
                    SetField(eng, "selectedHomeIndex", 0);
                    SetField(eng, "selectedAwayIndex", 1);
                    SetField(eng, "selectedDifficultyIndex", d);
                    SetField(eng, "selectedDurationIndex", 0);
                    Call(eng, "StartMatch");

                    object ai = GetField(eng, "aiController");
                    object baseProfile = GetField(ai, "BaseProfile");
                    float press = (float)baseProfile.GetType().GetField("pressAggression").GetValue(baseProfile);
                    GameDifficulty diff = (GameDifficulty)GetField(ai, "Difficulty");
                    prevPress[d] = press;

                    Check(string.Format("T05b.d{0} La dificultad del menu llega a la IA", d),
                        (int)diff == d,
                        string.Format("menu={0} -> AIController.Difficulty={1} (presion={2:F2})", d, diff, press));
                }
                bool mono = true;
                for (int d = 1; d < 4; d++) if (prevPress[d] <= prevPress[d - 1]) mono = false;
                Check("T05b.e La agresividad de la IA sube con la dificultad", mono,
                    string.Format("presion por nivel: {0:F2} / {1:F2} / {2:F2} / {3:F2}",
                        prevPress[0], prevPress[1], prevPress[2], prevPress[3]));
            }
            catch (Exception ex)
            {
                Check("T05b Cableado", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestFullMatches()
        {
            Section("T06  Partidos completos headless (4 dificultades x 12 cruces de equipo)");
            string[] teamNames = { "BAR", "RMA", "ARG", "VEN" };
            int totalGoals = 0, totalMatches = 0, exceptions = 0, zeroGoalMatches = 0;
            int totalFrames = 0;
            Dictionary<string, int> goalsByDiff = new Dictionary<string, int>();

            for (int diff = 0; diff < 4; diff++)
            {
                for (int h = 0; h < 4; h++)
                {
                    for (int a = 0; a < 4; a++)
                    {
                        if (h == a) continue;
                        totalMatches++;
                        try
                        {
                            object eng = NewEngine();
                            SetField(eng, "selectedHomeIndex", h);
                            SetField(eng, "selectedAwayIndex", a);
                            SetField(eng, "selectedDifficultyIndex", diff);
                            SetField(eng, "selectedDurationIndex", 0);
                            Call(eng, "StartMatch");

                            int hs = 0, aw = 0, frames = 0;
                            bool sawHalf = false, sawFull = false, bad = false;
                            string badDetail = "";
                            int maxFrames = 30 * 60 * 4;
                            object ball = BallOf(eng);
                            object[] blue = BlueOf(eng);

                            while (frames < maxFrames)
                            {
                                DriveUser(eng, ball, blue);
                                Call(eng, "UpdateGame");
                                Call(eng, "RenderFrame");
                                frames++;

                                hs = Score(eng, "homeScore");
                                aw = Score(eng, "awayScore");
                                string per = Period(eng);

                                if (per == "HalfTimeBreak" && !sawHalf) sawHalf = true;
                                if (per == "FullTimeFinished") { sawFull = true; break; }

                                float bx = (float)GetField(ball, "X"), by = (float)GetField(ball, "Y");
                                if (!IsFinite(bx) || !IsFinite(by)) { bad = true; badDetail = "balon NaN/Inf en frame " + frames; break; }

                                object[] ps = BlueOf(eng);
                                object[] prs = RedOf(eng);
                                for (int i = 0; i < ps.Length && !bad; i++)
                                {
                                    float px = (float)GetField(ps[i], "X"), py = (float)GetField(ps[i], "Y");
                                    float stam = (float)GetField(ps[i], "Stamina");
                                    if (!IsFinite(px) || !IsFinite(py)) { bad = true; badDetail = "jugador azul NaN"; }
                                    else if (px < 5.9f || px > 114.1f || py < 3.9f || py > 36.1f) { bad = true; badDetail = string.Format("jugador azul fuera de campo ({0:F1},{1:F1})", px, py); }
                                    else if (!IsFinite(stam)) { bad = true; badDetail = "stamina NaN"; }
                                }
                                for (int i = 0; i < prs.Length && !bad; i++)
                                {
                                    float px = (float)GetField(prs[i], "X"), py = (float)GetField(prs[i], "Y");
                                    if (!IsFinite(px) || !IsFinite(py)) { bad = true; badDetail = "jugador rojo NaN"; }
                                    else if (px < 5.9f || px > 114.1f || py < 3.9f || py > 36.1f) { bad = true; badDetail = string.Format("jugador rojo fuera de campo ({0:F1},{1:F1})", px, py); }
                                }
                                if (bad) break;

                                if (per == "HalfTimeBreak")
                                {
                                    SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                                    SetField(eng, "periodTimerSeconds", 0f);
                                    Call(eng, "ResetToKickoff");
                                }
                            }

                            totalFrames += frames;
                            totalGoals += hs + aw;
                            if (!goalsByDiff.ContainsKey(diff.ToString())) goalsByDiff[diff.ToString()] = 0;
                            goalsByDiff[diff.ToString()] += hs + aw;
                            if (hs + aw == 0) zeroGoalMatches++;

                            bool ok = !bad && sawHalf && sawFull;
                            Check(string.Format("T06 {0} vs {1} [dif={2}]", teamNames[h], teamNames[a], diff), ok,
                                string.Format("marcador {0}-{1} frames={2} descanso={3} final={4}{5}",
                                    hs, aw, frames, sawHalf, sawFull, bad ? " | ANOMALIA: " + badDetail : ""));
                        }
                        catch (Exception ex)
                        {
                            exceptions++;
                            Check(string.Format("T06 {0} vs {1} [dif={2}]", teamNames[h], teamNames[a], diff), false,
                                "EXCEPCION: " + ex.GetType().Name + ": " + ex.Message);
                        }
                    }
                }
            }
            Console.WriteLine("  [INFO] Partidos simulados: " + totalMatches + " | frames totales: " + totalFrames +
                              " | goles totales: " + totalGoals + " | partidos sin gol: " + zeroGoalMatches + " | excepciones: " + exceptions);
            Check("T06.resumen Sin excepciones en la simulacion masiva", exceptions == 0, exceptions + " excepciones");
            Check("T06.goles Se marcan goles en los partidos", totalGoals > 0, totalGoals + " goles en " + totalMatches + " partidos");
            Note("Goles por nivel de dificultad: " + string.Join(", ", GetPairs(goalsByDiff)));
            if (zeroGoalMatches > 0)
                Note("ATENCION: " + zeroGoalMatches + " partidos terminaron 0-0 (posible IA demasiado pasiva o porteria infranqueable)");
        }
        static string[] GetPairs(Dictionary<string, int> d)
        {
            List<string> l = new List<string>();
            foreach (KeyValuePair<string, int> kv in d) l.Add("dif" + kv.Key + "=" + kv.Value + " goles");
            return l.ToArray();
        }

        // =====================================================================
        // Analitica de partido: donde esta el balon, quien lo tiene, cuantos
        // disparos hay y cuantos para. Sirve para detectar el "0-0 cronico".
        // =====================================================================
        static void TestGameplayAnalytics()
        {
            Section("T11  Analitica de partido (posesion, zonas, disparos, atajadas)");
            int diff = 3; // Leyenda
            object eng = NewSeededEngine(5100);
            SetField(eng, "selectedHomeIndex", 0);
            SetField(eng, "selectedAwayIndex", 1);
            SetField(eng, "selectedDifficultyIndex", diff);
            SetField(eng, "selectedDurationIndex", 0);
            Call(eng, "StartMatch");

            object ai = GetField(eng, "aiController");
            object ball = BallOf(eng);
            object[] blue = BlueOf(eng);
            object[] red = RedOf(eng);

            int frames = 0;
            int possBlue = 0, possRed = 0, possNone = 0;
            int zoneLeft = 0, zoneMid = 0, zoneRight = 0;
            int shotsLeft = 0, shotsRight = 0;     // disparos hacia la porteria izquierda / derecha
            int onTarget = 0;
            int saves = 0, throwIns = 0, goalKicks = 0, corners = 0;
            int stuckFrames = 0;
            int lastSaveMsgTimer = 0;
            float prevVx = 0f;
            bool prevControlled = (bool)GetField(ball, "IsControlled");
            string prevState = MState(eng);
            int maxFrames = 30 * 60 * 4;

            while (frames < maxFrames)
            {
                DriveUser(eng, ball, blue);
                Call(eng, "UpdateGame");
                frames++;

                float bx = (float)GetField(ball, "X");
                float by = (float)GetField(ball, "Y");
                float vx = (float)GetField(ball, "Vx");
                bool ctrl = (bool)GetField(ball, "IsControlled");
                float sp = BallSpeed(ball);

                // posesion
                if (ctrl)
                {
                    bool found = false;
                    for (int i = 0; i < red.Length; i++) if ((bool)GetField(red[i], "HasBall")) { possRed++; found = true; break; }
                    if (!found) { for (int i = 0; i < blue.Length; i++) if ((bool)GetField(blue[i], "HasBall")) { possBlue++; found = true; break; } }
                    if (!found) possNone++;
                }
                else possNone++;

                // zona del balon
                if (bx < 40f) zoneLeft++; else if (bx > 80f) zoneRight++; else zoneMid++;

                // deteccion de disparo: el balon pasa de controlado a libre con velocidad alta
                if (!ctrl && prevControlled && sp > 1.5f)
                {
                    if (vx < -0.5f) shotsLeft++; else if (vx > 0.5f) shotsRight++;
                }
                // disparo en puerta: el balon cruza la linea de gol dentro del arco
                if (sp > 0.8f && ((vx < 0 && bx < 10.5f && by >= 17f && by <= 23f) || (vx > 0 && bx > 109.5f && by >= 17f && by <= 23f)))
                    onTarget++;

                // atajadas: el motor publica un mensaje al parar un gol
                int smt = (int)GetField(ai, "SaveMessageTimer");
                if (smt > 0 && lastSaveMsgTimer == 0) saves++;
                lastSaveMsgTimer = smt;

                // balon atascado en una esquina
                if (sp < 0.12f && (bx < 16f || bx > 104f) && (by < 9f || by > 31f)) stuckFrames++;

                string st = MState(eng);
                if (st != prevState)
                {
                    if (st == "ThrowInReset") throwIns++;
                    else if (st == "GoalKickReset") goalKicks++;
                    else if (st == "CornerReset") corners++;
                    prevState = st;
                }
                prevControlled = ctrl;

                if (Period(eng) == "HalfTimeBreak")
                {
                    SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                    SetField(eng, "periodTimerSeconds", 0f);
                    Call(eng, "ResetToKickoff");
                }
                if (Period(eng) == "FullTimeFinished") break;
            }

            int total = frames;
            Console.WriteLine("  [INFO] frames simulados            : " + total);
            Console.WriteLine("  [INFO] posesion local (equipo azul): " + (100.0 * possBlue / total).ToString("F1") + "%  (" + possBlue + " frames)");
            Console.WriteLine("  [INFO] posesion visitante (rojo)   : " + (100.0 * possRed / total).ToString("F1") + "%  (" + possRed + " frames)");
            Console.WriteLine("  [INFO] balon suelto / en disputa    : " + (100.0 * possNone / total).ToString("F1") + "%");
            Console.WriteLine("  [INFO] zona del balon -> izq " + (100.0 * zoneLeft / total).ToString("F1") + "% | centro " + (100.0 * zoneMid / total).ToString("F1") + "% | der " + (100.0 * zoneRight / total).ToString("F1") + "%");
            Console.WriteLine("  [INFO] disparos -> hacia porteria izq: " + shotsLeft + " | hacia porteria der: " + shotsRight);
            Console.WriteLine("  [INFO] balon en puerta (on target)  : " + onTarget);
            Console.WriteLine("  [INFO] atajadas de portero          : " + saves);
            Console.WriteLine("  [INFO] saques de banda / de arco    : " + throwIns + " / " + goalKicks);
            Console.WriteLine("  [INFO] saques de esquina           : " + corners);
            Console.WriteLine("  [INFO] frames con balon atascado en esquina: " + stuckFrames + " (" + (100.0 * stuckFrames / total).ToString("F1") + "%)");
            Console.WriteLine("  [INFO] marcador final              : " + Score(eng, "homeScore") + "-" + Score(eng, "awayScore"));

            Check("T11.a El balon se mueve por toda la cancha", zoneLeft > 0 && zoneMid > 0 && zoneRight > 0,
                string.Format("izq={0} centro={1} der={2} frames", zoneLeft, zoneMid, zoneRight));
            Check("T11.b Se generan disparos", shotsLeft + shotsRight > 0, (shotsLeft + shotsRight) + " disparos detectados");
            Check("T11.c Hay mas posesion disputada que de un solo equipo", possNone > 0,
                string.Format("balon suelto {0}%", (100.0 * possNone / total).ToString("F1")));
            Check("T11.d El balon no se queda atrapado en una esquina", stuckFrames < total * 0.05,
                string.Format("{0} frames atascado ({1:F1}%) de {2}", stuckFrames, 100.0 * stuckFrames / total, total));
            Check("T11.e Los porteros intervene", saves > 0, saves + " atajadas registradas");

            if (shotsLeft + shotsRight > 0)
                Note(string.Format("Ratio de gol por disparo: {0} gol(es) / {1} disparo(s) detectados. {2} atajadas.",
                    Score(eng, "homeScore") + Score(eng, "awayScore"), shotsLeft + shotsRight, saves));
        }

        // =====================================================================
        // Traza temporal: muestra quien lleva el balon y donde esta cada jugador.
        // =====================================================================
        static void TestBallStuckTrace()
        {
            Section("T12  Traza temporal del partido (Leyenda, BAR vs RMA)");
            object eng = NewEngine();
            SetField(eng, "selectedHomeIndex", 0);
            SetField(eng, "selectedAwayIndex", 1);
            SetField(eng, "selectedDifficultyIndex", 3);
            SetField(eng, "selectedDurationIndex", 0);
            Call(eng, "StartMatch");

            object ball = BallOf(eng);
            object[] blue = BlueOf(eng);
            object[] red = RedOf(eng);

            Console.WriteLine("  frame |  balon (x,y) ctrl vel | portador                       | azul: GK  DEF1 DEF2 FWD1 FWD2 (x)        | rojo: GK  DEF1 DEF2 FWD1 FWD2 (x)");
            for (int f = 0; f <= 1800; f++)
            {
                DriveUser(eng, ball, blue);
                Call(eng, "UpdateGame");
                if (f % 120 != 0) continue;

                float bx = (float)GetField(ball, "X"), by = (float)GetField(ball, "Y");
                bool ctrl = (bool)GetField(ball, "IsControlled");
                float sp = BallSpeed(ball);

                // Reproducir EXACTAMENTE lo que ve la IA (GetBallCarrier):
                // primero el equipo LOCAL (azul), despues el visitante (rojo).
                string carrier = "(libre) - IA ve: nadie";
                for (int i = 0; i < blue.Length; i++)
                    if ((bool)GetField(blue[i], "HasBall")) { carrier = "AZUL #" + GetField(blue[i], "Number") + " " + GetField(blue[i], "Role") + " @" + ((float)GetField(blue[i], "X")).ToString("F0"); break; }
                if (carrier.StartsWith("(libre)"))
                    for (int i = 0; i < red.Length; i++)
                        if ((bool)GetField(red[i], "HasBall")) { carrier = "ROJO #" + GetField(red[i], "Number") + " " + GetField(red[i], "Role") + " @" + ((float)GetField(red[i], "X")).ToString("F0"); break; }

                string bp = "";
                for (int i = 0; i < blue.Length; i++) bp += ((float)GetField(blue[i], "X")).ToString("F0") + " ";
                string rp = "";
                for (int i = 0; i < red.Length; i++) rp += ((float)GetField(red[i], "X")).ToString("F0") + " ";

                Console.WriteLine(string.Format("  {0,5} | {1,6:F1},{2,5:F1} {3} {4,4:F2} | {5,-31} | {6} | {7}",
                    f, bx, by, ctrl ? "C" : " ", sp, carrier, bp, rp));

                if (Period(eng) == "HalfTimeBreak")
                {
                    SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                    SetField(eng, "periodTimerSeconds", 0f);
                    Call(eng, "ResetToKickoff");
                }
            }
        }

        // =====================================================================
        // "Usuario bot": simula a un jugador humano competente para que las
        // simulaciones headless reflejen partido real (si no, el jugador
        // controlado se queda quieto con el balon y el partido se congela).
        // =====================================================================
        static int botCharge = 0;
        static void DriveUser(object eng, object ballObj, object[] blue)
        {
            int ctrl = (int)GetField(eng, "controlledIndex");
            if (ctrl < 0 || ctrl >= blue.Length) return;
            object p = blue[ctrl];

            bool hasBall = (bool)GetField(p, "HasBall");
            float px = (float)GetField(p, "X"), py = (float)GetField(p, "Y");
            float bx = (float)GetField(ballObj, "X"), by = (float)GetField(ballObj, "Y");

            float targetX, targetY;
            if (hasBall)
            {
                // Posicion de tiro realista: acercarse al area pero NO meterse
                // en la linea de gol (x=110), si no el gol seria trivial.
                targetX = 92f;
                targetY = 20f;
            }
            else
            {
                // Ir al balon, sin pasarse de la frontal del area rival
                targetX = Math.Min(bx, 100f);
                targetY = by;
            }

            float dx = targetX - px, dy = targetY - py;
            bool up = dy < -0.6f, down = dy > 0.6f, left = dx < -0.6f, right = dx > 0.6f;
            if (!up && !down) { /* horizontal only */ }
            Call(p, "UpdateControlled", up, down, left, right, true);

            if (hasBall && px >= 88f)
            {
                botCharge++;
                // Carga completa (~13 frames -> potencia 2.86) para un tiro creible
                if (botCharge < 13) Call(eng, "HandleShooting", true, false, false, p);
                else { Call(eng, "HandleShooting", false, false, false, p); botCharge = 0; }
            }
            else botCharge = 0;
        }

        // =====================================================================
        // REGRESION: invariante de posesion (un solo dueño del balon) y
        // coherencia entre el poseedor real y el que percibe la IA.
        // =====================================================================
        static void TestPossessionInvariant()
        {
            Section("T13  Invariante de posesion (un solo dueño) y coherencia con la IA");
            int multiOwnerFrames = 0;
            int mismatchFrames = 0;
            int totalFrames = 0;
            int ballMoved = 0;
            float minX = 999f, maxX = -999f;
            string worstDetail = "";

            for (int diff = 0; diff < 4; diff++)
            {
              for (int seed = 1000; seed < 1040; seed++)
              {
                object eng = NewSeededEngine(seed);
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", diff);
                SetField(eng, "selectedDurationIndex", 0);
                Call(eng, "StartMatch");

                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                object[] red = RedOf(eng);
                float prevBX = (float)GetField(ball, "X");

                for (int f = 0; f < 1800; f++)
                {
                    DriveUser(eng, ball, blue);
                    Call(eng, "UpdateGame");
                    totalFrames++;

                    // 1) contar cuantos jugadores tienen HasBall a la vez
                    int owners = 0;
                    string who = "";
                    for (int i = 0; i < blue.Length; i++) if ((bool)GetField(blue[i], "HasBall")) { owners++; who += "B" + GetField(blue[i], "Number") + " "; }
                    for (int i = 0; i < red.Length; i++) if ((bool)GetField(red[i], "HasBall")) { owners++; who += "R" + GetField(red[i], "Number") + " "; }
                    if (owners > 1) { multiOwnerFrames++; if (worstDetail.Length == 0) worstDetail = "dif" + diff + ": " + owners + " dueños -> " + who; }

                    // 2) el poseedor que ve la IA debe ser el mas cercano al balon
                    if (owners == 1)
                    {
                        object owner = null;
                        for (int i = 0; i < blue.Length && owner == null; i++) if ((bool)GetField(blue[i], "HasBall")) owner = blue[i];
                        for (int i = 0; i < red.Length && owner == null; i++) if ((bool)GetField(red[i], "HasBall")) owner = red[i];

                        float ox = (float)GetField(owner, "X"), oy = (float)GetField(owner, "Y");
                        float bx = (float)GetField(ball, "X"), by = (float)GetField(ball, "Y");
                        float od = (float)Math.Sqrt((bx - ox) * (bx - ox) + ((by - oy) * 1.8f) * ((by - oy) * 1.8f));

                        // distancia al jugador mas cercano (de cualquiera de los dos equipos)
                        float nearest = 999f;
                        for (int i = 0; i < blue.Length; i++)
                        {
                            float px = (float)GetField(blue[i], "X"), py = (float)GetField(blue[i], "Y");
                            float d = (float)Math.Sqrt((bx - px) * (bx - px) + ((by - py) * 1.8f) * ((by - py) * 1.8f));
                            if (d < nearest) nearest = d;
                        }
                        for (int i = 0; i < red.Length; i++)
                        {
                            float px = (float)GetField(red[i], "X"), py = (float)GetField(red[i], "Y");
                            float d = (float)Math.Sqrt((bx - px) * (bx - px) + ((by - py) * 1.8f) * ((by - py) * 1.8f));
                            if (d < nearest) nearest = d;
                        }
                        // el dueño debe estar a menos de 3.2 celdas del balon
                        if (od > 3.3f)
                        {
                            mismatchFrames++;
                            if (worstDetail.Length == 0)
                                worstDetail = "dif" + diff + ": dueño a " + od.ToString("F1") + " celdas | equipo " +
                                             GetField(owner, "TeamId") + " rol " + GetField(owner, "Role") +
                                             " | balon ctrl=" + GetField(ball, "IsControlled") +
                                             " vel=" + ((float)GetField(ball, "Vx")).ToString("F2") +
                                             " spin=" + ((float)GetField(ball, "Spin")).ToString("F2");
                        }
                    }

                    float bx2 = (float)GetField(ball, "X");
                    if (Math.Abs(bx2 - prevBX) > 0.5f) ballMoved++;
                    prevBX = bx2;
                    if (bx2 < minX) minX = bx2;
                    if (bx2 > maxX) maxX = bx2;

                    if (Period(eng) == "HalfTimeBreak")
                    {
                        SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                        SetField(eng, "periodTimerSeconds", 0f);
                        Call(eng, "ResetToKickoff");
                    }
                }
              }
            }

            Check("T13.a Nunca hay dos dueños del balón a la vez", multiOwnerFrames == 0,
                multiOwnerFrames + " frames con >1 dueño de " + totalFrames + (worstDetail.Length > 0 ? " | " + worstDetail : ""));
            Check("T13.b El dueño está siempre junto al balón", mismatchFrames == 0,
                mismatchFrames + " frames con el dueño a más de 3.2 celdas" + (worstDetail.Length > 0 ? " | " + worstDetail : ""));
            Check("T13.c El balón recorre la cancha de verdad", maxX - minX > 60f,
                string.Format("recorrido en X: min={0:F1} max={1:F1} (amplitud {2:F1}) | frames con movimiento: {3}",
                    minX, maxX, maxX - minX, ballMoved));
        }

        // =====================================================================
        // Mide hasta donde llega el balon en los disparos y donde los para
        // el portero. Sirve para detectar un portero "muro infranqueable".
        // =====================================================================
        static void TestGoalkeeperWall()
        {
            Section("T14  Efficacy del portero (¿muro infranqueable?)");
            int shots = 0, saves = 0, onTarget = 0, goals = 0;
            int attemptsRight = 0, attemptsLeft = 0;
            float minLeftX = 999f, minRightX = -999f;
            float sumStopX = 0f; int stopCount = 0;
            bool wasInBox = false;

            for (int diff = 0; diff < 4; diff++)
            {
                object eng = NewSeededEngine(2000 + diff);
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", diff);
                SetField(eng, "selectedDurationIndex", 0);
                Call(eng, "StartMatch");

                object ai = GetField(eng, "aiController");
                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                bool prevControlled = (bool)GetField(ball, "IsControlled");
                int lastSaveTimer = 0;
                bool trackingShot = false;

                for (int f = 0; f < 3600; f++)
                {
                    DriveUser(eng, ball, blue);
                    Call(eng, "UpdateGame");

                    float bx = (float)GetField(ball, "X");
                    float by = (float)GetField(ball, "Y");
                    bool ctrl = (bool)GetField(ball, "IsControlled");
                    float sp = BallSpeed(ball);

                    if (!ctrl && prevControlled && sp > 1.5f)
                    {
                        shots++; trackingShot = true;
                    }
                    prevControlled = ctrl;

                    if (trackingShot)
                    {
                        if (bx < minLeftX) minLeftX = bx;
                        if (bx > minRightX) minRightX = bx;
                        // La ventana se cierra cuando alguien controla el balon
                        // o se detiene. Antes se cerraba con CUALQUIER atajada
                        // (incluidas las del arco contrario), asi que la medida
                        // dependia del azar de la simulacion.
                        if (ctrl || sp < 0.4f) trackingShot = false;
                    }

                    int st = (int)GetField(ai, "SaveMessageTimer");
                    if (st > 0 && lastSaveTimer == 0)
                    {
                        saves++; stopCount++; sumStopX += bx;
                    }
                    lastSaveTimer = st;

                    if (bx < 10.5f || bx > 109.5f) onTarget++;

                    // Intento de gol real: el balon cruza la linea de gol DENTRO del arco
                    if (bx >= 110f && by >= 17f && by <= 23f && !wasInBox) attemptsRight++;
                    if (bx <= 10f && by >= 17f && by <= 23f && !wasInBox) attemptsLeft++;
                    wasInBox = (bx >= 110f && by >= 17f && by <= 23f) || (bx <= 10f && by >= 17f && by <= 23f);

                    if (Period(eng) == "HalfTimeBreak")
                    {
                        SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                        SetField(eng, "periodTimerSeconds", 0f);
                        Call(eng, "ResetToKickoff");
                        wasInBox = false;
                    }
                }
                goals += Score(eng, "homeScore") + Score(eng, "awayScore");
            }

            float avgStop = stopCount > 0 ? sumStopX / stopCount : 0f;
            Console.WriteLine("  [INFO] disparos totales          : " + shots);
            Console.WriteLine("  [INFO] atajadas                   : " + saves + "  (" + (shots > 0 ? (100.0 * saves / shots).ToString("F0") : "0") + "% de los disparos)");
            Console.WriteLine("  [INFO] X media donde se para el balon: " + avgStop.ToString("F1") + " (linea de gol = 10 / 110)");
            Console.WriteLine("  [INFO] X mas cercano a la porteria izquierda alcanzado: " + minLeftX.ToString("F1"));
            Console.WriteLine("  [INFO] frames con balon en linea de gol: " + onTarget);
            Console.WriteLine("  [INFO] INTENTOS DE GOL (balon cruza dentro del arco): der=" + attemptsRight + " izq=" + attemptsLeft);
            Console.WriteLine("  [INFO] goles en 4 partidos completos: " + goals);
            Console.WriteLine("  [INFO] GOLES por partido (promedio): " + (goals / 4.0).ToString("F2") + "  [realismo: ~2.7]");

            Check("T14.a Los disparos llegan a la zona de porteria", minLeftX < 30f,
                "el disparo mas cercano llego a X=" + minLeftX.ToString("F1") + " (la porteria esta en X=10)");
            Check("T14.b El portero no es una muralla impenetrable", (goals > 0) || (onTarget > 0),
                goals + " goles y " + onTarget + " frames en linea de gol");
        }
        static void maxRightX(float v) { }

        // =====================================================================
        // Dispara con el motor real (HandleShooting) desde distintas
        // posiciones y comprueba DONDE cruza la linea de gol.
        // =====================================================================
        static void TestShotAccuracy()
        {
            Section("T15  Precision del disparo (¿el tiro llega al arco?)");
            Console.WriteLine("  posicion del tirador |  Y al cruzar la linea de gol |  dentro del arco (17..23)?");
            int onTarget = 0, total = 0;

            float[] xs = { 72f, 82f, 92f };
            float[] ys = { 13f, 20f, 27f };
            for (int xi = 0; xi < xs.Length; xi++)
            {
                for (int yi = 0; yi < ys.Length; yi++)
                {
                    object eng = NewEngine();
                    SetField(eng, "selectedHomeIndex", 0);
                    SetField(eng, "selectedAwayIndex", 1);
                    SetField(eng, "selectedDifficultyIndex", 1);
                    Call(eng, "StartMatch");

                    object ball = BallOf(eng);
                    object field = GetField(eng, "field");
                    object[] blue = BlueOf(eng);
                    int ctrl = (int)GetField(eng, "controlledIndex");
                    object c = blue[ctrl];

                    SetField(c, "X", xs[xi]);
                    SetField(c, "Y", ys[yi]);
                    SetField(c, "DirX", 1f);
                    SetField(c, "DirY", 0f);
                    SetField(c, "HasBall", true);
                    SetField(ball, "X", xs[xi] + 1.35f);
                    SetField(ball, "Y", ys[yi]);
                    SetField(ball, "IsControlled", true);
                    SetField(ball, "Vx", 0f);
                    SetField(ball, "Vy", 0f);

                    for (int i = 0; i < 12; i++) Call(eng, "HandleShooting", true, false, false, c);
                    Call(eng, "HandleShooting", false, false, false, c);

                    float crossY = -999f;
                    for (int i = 0; i < 300; i++)
                    {
                        Call(ball, "Update");
                        float bx = (float)GetField(ball, "X");
                        float by = (float)GetField(ball, "Y");
                        // Se mide la trayectoria pura: sin la colision con los postes,
                        // para aislar la matematica de punteria.
                        if (bx >= 110f) { crossY = by; break; }
                        if (BallSpeed(ball) < 0.05f) { crossY = by; break; }
                    }

                    total++;
                    bool hit = crossY >= 17f && crossY <= 23f;
                    if (hit) onTarget++;
                    Console.WriteLine(string.Format("       ({0,5:F0}, {1,4:F0})         |        {2,8:F2}   (error {3,6:F2})  |  {4}",
                        xs[xi], ys[yi], crossY, crossY - 20f, hit ? "SI" : "NO (fuera)"));
                }
            }
            Console.WriteLine("  [INFO] disparos dentro del arco: " + onTarget + " / " + total);

            Check("T15.a Todos los disparos al arco llegan dentro del arco", onTarget == total,
                onTarget + " / " + total + " disparos dentro del arco (17..23)");
        }

        // =====================================================================
        // DETECCION DE BLOQUEOS: si ni el balon ni ningun jugador cambian de
        // posicion durante mucho tiempo, el partido esta "congelado".
        // =====================================================================
        static void TestDeadlockDetection()
        {
            Section("T16  Deteccion de bloqueos (partido congelado)");
            int worstStreak = 0;
            string worstInfo = "";
            int deadlockedMatches = 0;

            for (int diff = 0; diff < 4; diff++)
            {
                for (int h = 0; h < 4; h += 3)
                {
                    object eng = NewEngine();
                    SetField(eng, "selectedHomeIndex", h);
                    SetField(eng, "selectedAwayIndex", (h + 1) % 4);
                    SetField(eng, "selectedDifficultyIndex", diff);
                    SetField(eng, "selectedDurationIndex", 0);
                    Call(eng, "StartMatch");

                    object ball = BallOf(eng);
                    object[] blue = BlueOf(eng);
                    object[] red = RedOf(eng);

                    int streak = 0;
                    int longest = 0;
                    string info = "";
                    float prevSum = -99999f;

                    for (int f = 0; f < 3600; f++)
                    {
                        DriveUser(eng, ball, blue);
                        Call(eng, "UpdateGame");

                        float bx = (float)GetField(ball, "X"), by = (float)GetField(ball, "Y");
                        float sum = bx + by;
                        for (int i = 0; i < blue.Length; i++) sum += (float)GetField(blue[i], "X") + (float)GetField(blue[i], "Y");
                        for (int i = 0; i < red.Length; i++) sum += (float)GetField(red[i], "X") + (float)GetField(red[i], "Y");

                        if (Math.Abs(sum - prevSum) < 0.0001f)
                        {
                            streak++;
                            if (streak > longest)
                            {
                                longest = streak;
                                info = "dif" + diff + " " + h + "v" + ((h + 1) % 4) + ": frame " + f +
                                       ", balon en (" + bx.ToString("F1") + "," + by.ToString("F1") + ")";
                            }
                        }
                        else { streak = 0; }
                        prevSum = sum;

                        if (Period(eng) == "HalfTimeBreak")
                        {
                            SetField(eng, "currentPeriod", MatchPeriod.SecondHalf);
                            SetField(eng, "periodTimerSeconds", 0f);
                            Call(eng, "ResetToKickoff");
                        }
                        if (Period(eng) == "FullTimeFinished") break;
                    }

                    if (longest > worstStreak) { worstStreak = longest; worstInfo = info; }
                    if (longest > 120) deadlockedMatches++;
                }
            }

            Console.WriteLine("  [INFO] racha maxima sin movimiento: " + worstStreak + " frames (" + (worstStreak / 30.0).ToString("F1") + " s) | " + worstInfo);
            Check("T16.a Ningun partido se queda congelado", deadlockedMatches == 0,
                deadlockedMatches + " partidos con mas de 4 s sin movimiento (max " + worstStreak + " frames)");
        }

        // =====================================================================
        // FATIGA (la resistencia afecta al rendimiento) y EFECTO (curva).
        // =====================================================================
        static void TestFatigueAndSpin()
        {
            Section("T17  Fatiga por resistencia y efecto Magnus");
            try
            {
                // --- Fatiga ---
                object fresh = Activator.CreateInstance(tPlayer, new object[] {
                    0, "T", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });
                object tired = Activator.CreateInstance(tPlayer, new object[] {
                    0, "T", 9, 1, PlayerRole.Forward, 50f, 20f,
                    ConsoleColor.White, ConsoleColor.Black, 1.0f, 1.0f });
                SetField(tired, "Stamina", 0f);

                for (int i = 0; i < 10; i++)
                {
                    Call(fresh, "UpdateControlled", false, false, false, true, false);
                    Call(tired, "UpdateControlled", false, false, false, true, false);
                }
                float dFresh = (float)GetField(fresh, "X") - 50f;
                float dTired = (float)GetField(tired, "X") - 50f;
                Check("T17.a El jugador cansado corre mas despacio", dTired < dFresh,
                    string.Format("energía 100 -> {0:F2} celdas | energía 0 -> {1:F2} celdas", dFresh, dTired));

                float fFat = (float)Call(fresh, "GetFatigueFactor");
                float tFat = (float)Call(tired, "GetFatigueFactor");
                Check("T17.b El factor de fatiga es correcto", fFat > 0.99f && tFat < 0.80f,
                    string.Format("factor energía 100 = {0:F3} | energía 0 = {1:F3}", fFat, tFat));

                // --- Efecto Magnus ---
                object ball = Activator.CreateInstance(tBall, new object[] { 60f, 20f });
                Call(ball, "Kick", 1f, 0f, 2.6f);
                SetField(ball, "Spin", 0f);
                for (int i = 0; i < 30; i++) Call(ball, "Update");
                float straightY = (float)GetField(ball, "Y");

                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 1f, 0f, 2.6f);
                SetField(ball, "Spin", 1f);
                for (int i = 0; i < 30; i++) Call(ball, "Update");
                float curvedY = (float)GetField(ball, "Y");

                Check("T17.c El efecto Magnus curva el balon", Math.Abs(curvedY - straightY) > 0.5f,
                    string.Format("sin efecto Y={0:F2} | con efecto Y={1:F2} (desviación {2:F2} celdas)",
                        straightY, curvedY, curvedY - straightY));

                // La prediccion debe coincidir con la simulacion real (el portero
                // tiene que anticipar la curva, no la recta).
                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 1f, 0f, 2.6f);
                SetField(ball, "Spin", 0.9f);
                object[] pr = new object[] { 25, 0f, 0f };
                CallOut(ball, "PredictPosition", pr);
                float px = (float)pr[1], py = (float)pr[2];
                for (int i = 0; i < 25; i++) Call(ball, "Update");
                float rx = (float)GetField(ball, "X"), ry = (float)GetField(ball, "Y");
                float err = (float)Math.Sqrt((px - rx) * (px - rx) + (py - ry) * (py - ry));
                Check("T17.d La prediccion incluye el efecto", err < 0.6f,
                    string.Format("predicho=({0:F2},{1:F2}) real=({2:F2},{3:F2}) error={4:F3}", px, py, rx, ry, err));

                // El giro se disipa con la friccion
                Call(ball, "Reset", 60f, 20f);
                Call(ball, "Kick", 1f, 0f, 2.6f);
                SetField(ball, "Spin", 1f);
                for (int i = 0; i < 400; i++) Call(ball, "Update");
                Check("T17.e El efecto se disipa con el tiempo", Math.Abs((float)GetField(ball, "Spin")) < 0.05f,
                    "Spin final = " + ((float)GetField(ball, "Spin")).ToString("F4"));
            }
            catch (Exception ex)
            {
                Check("T17 Fatiga/Efecto", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // El portero del usuario NO debe lanzar el balon contra el arco contrario.
        // =====================================================================
        static void TestGoalkeeperDoesNotShoot()
        {
            Section("T18  El portero saca, no dispara al arco contrario");
            try
            {
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                Call(eng, "StartMatch");

                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                object gk = blue[0];
                SetField(eng, "controlledIndex", 0);

                float gkX = (float)GetField(gk, "X");
                SetField(gk, "X", 12f);
                SetField(gk, "Y", 20f);
                SetField(ball, "X", 13.2f);
                SetField(ball, "Y", 20f);
                SetField(ball, "IsControlled", false);
                SetField(ball, "Vx", 0f);
                SetField(ball, "Vy", 0f);

                // Cargar y soltar el "disparo" con el portero
                for (int i = 0; i < 10; i++) Call(eng, "HandleShooting", true, false, false, gk);
                Call(eng, "HandleShooting", false, false, false, gk);

                float vx = (float)GetField(ball, "Vx");
                float vy = (float)GetField(ball, "Vy");
                Check("T18.a El portero saca hacia su propio campo (no al arco contrario)", vx > 0.5f,
                    string.Format("Vx={0:F2} Vy={1:F2} (un disparo erroneo seria Vx<0 hacia x=110)", vx, vy));

                // Y el portero rival (rojo) saca hacia la izquierda
                object eng2 = NewEngine();
                SetField(eng2, "selectedHomeIndex", 0);
                SetField(eng2, "selectedAwayIndex", 1);
                Call(eng2, "StartMatch");
                object ball2 = BallOf(eng2);
                object[] red = RedOf(eng2);
                object rgk = red[0];
                SetField(rgk, "X", 108f);
                SetField(rgk, "Y", 20f);
                SetField(ball2, "X", 106.8f);
                SetField(ball2, "Y", 20f);
                SetField(ball2, "IsControlled", false);
                SetField(ball2, "Vx", 0f);
                SetField(ball2, "Vy", 0f);
                for (int i = 0; i < 10; i++) Call(eng2, "HandleShooting", true, false, false, rgk);
                Call(eng2, "HandleShooting", false, false, false, rgk);
                float rvx = (float)GetField(ball2, "Vx");
                Check("T18.b El portero rival saca hacia su propio campo", rvx < -0.5f, "Vx = " + rvx.ToString("F2"));
            }
            catch (Exception ex)
            {
                Check("T18 Portero", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // Disparo con efecto: el jugador que se mueve lateralmente curva el
        // disparo. Debe curvarse, pero seguir siendo un disparo razonable.
        // =====================================================================
        static void TestCurvedShot()
        {
            Section("T19  Disparo con efecto (curva por golpeo lateral)");
            float straightY = -999f, curvedY = -999f;
            try
            {
                // Tiro recto: el jugador no se mueve lateralmente (DirY = 0)
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 1);
                Call(eng, "StartMatch");
                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                object c = blue[(int)GetField(eng, "controlledIndex")];
                SetField(c, "X", 90f); SetField(c, "Y", 20f);
                SetField(c, "DirX", 1f); SetField(c, "DirY", 0f);
                SetField(c, "HasBall", true);
                SetField(ball, "X", 91.35f); SetField(ball, "Y", 20f);
                SetField(ball, "IsControlled", true);
                SetField(ball, "Vx", 0f); SetField(ball, "Vy", 0f);
                for (int i = 0; i < 12; i++) Call(eng, "HandleShooting", true, false, false, c);
                Call(eng, "HandleShooting", false, false, false, c);
                for (int i = 0; i < 300; i++)
                {
                    Call(ball, "Update");
                    float bx = (float)GetField(ball, "X");
                    if (bx >= 110f) { straightY = (float)GetField(ball, "Y"); break; }
                    if (BallSpeed(ball) < 0.05f) { straightY = (float)GetField(ball, "Y"); break; }
                }

                // Tiro con efecto: el jugador corre hacia arriba al golpear
                object eng2 = NewEngine();
                SetField(eng2, "selectedHomeIndex", 0);
                SetField(eng2, "selectedAwayIndex", 1);
                SetField(eng2, "selectedDifficultyIndex", 1);
                Call(eng2, "StartMatch");
                object ball2 = BallOf(eng2);
                object[] blue2 = BlueOf(eng2);
                object c2 = blue2[(int)GetField(eng2, "controlledIndex")];
                SetField(c2, "X", 90f); SetField(c2, "Y", 20f);
                SetField(c2, "DirX", 0.85f); SetField(c2, "DirY", -0.52f);
                SetField(c2, "HasBall", true);
                SetField(ball2, "X", 91.35f); SetField(ball2, "Y", 20f);
                SetField(ball2, "IsControlled", true);
                SetField(ball2, "Vx", 0f); SetField(ball2, "Vy", 0f);
                for (int i = 0; i < 12; i++) Call(eng2, "HandleShooting", true, false, false, c2);
                Call(eng2, "HandleShooting", false, false, false, c2);
                for (int i = 0; i < 300; i++)
                {
                    Call(ball2, "Update");
                    float bx = (float)GetField(ball2, "X");
                    if (bx >= 110f) { curvedY = (float)GetField(ball2, "Y"); break; }
                    if (BallSpeed(ball2) < 0.05f) { curvedY = (float)GetField(ball2, "Y"); break; }
                }

                float dev = curvedY - straightY;
                Check("T19.a El disparo con efecto se desvía", Math.Abs(dev) > 0.4f,
                    string.Format("recto Y={0:F2} | con efecto Y={1:F2} (desviación {2:F2} celdas)", straightY, curvedY, dev));
                Check("T19.b La desviación es razonable (no se va de la cancha)", Math.Abs(dev) < 6f,
                    string.Format("desviación de {0:F2} celdas (límite 6)", dev));
            }
            catch (Exception ex)
            {
                Check("T19 Disparo con efecto", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // SAQUE DE ESQUINA: quien manda el balon fuera decide corner o arco.
        // =====================================================================
        static void TestCornerKicks()
        {
            Section("T20  Saque de esquina (corner vs saque de arco)");
            try
            {
                // ---------- a) Despeje del rival por SU linea de fondo ----------
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                Call(eng, "StartMatch");
                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                object[] red = RedOf(eng);

                SetField(ball, "X", 112f);
                SetField(ball, "Y", 12f);            // fuera del arco (17..23)
                SetField(ball, "LastKicker", red[2]); // lo mando fuera el que defiende
                Call(eng, "CheckMatchBoundaries");

                Check("T20.a Despeje del defensor por su fondo = CORNER", MState(eng) == "CornerReset",
                    "estado = " + MState(eng));
                Check("T20.b El corner es del equipo atacante (usuario)",
                    (int)GetField(eng, "restartCornerTeam") == 1,
                    "equipo que saca = " + GetField(eng, "restartCornerTeam"));

                // ---------- Se coloca el corner ----------
                Call(eng, "ResetToCorner");
                float bx = (float)GetField(ball, "X");
                float by = (float)GetField(ball, "Y");
                Check("T20.c El balon queda en la esquina derecha",
                    bx > 105f && (by < 8f || by > 32f),
                    string.Format("balon en ({0:F1}, {1:F1})", bx, by));

                int ci = (int)GetField(eng, "controlledIndex");
                string role = GetField(blue[ci], "Role").ToString();
                Check("T20.d El usuario saca el corner (no el portero)", ci != 0 && role != "Goalkeeper",
                    "indice controlado = " + ci + " rol = " + role);

                float tdx = (float)GetField(blue[ci], "X") - bx;
                float tdy = ((float)GetField(blue[ci], "Y") - by) * 1.8f;
                float tdist = (float)Math.Sqrt(tdx * tdx + tdy * tdy);
                Check("T20.e El ejecutor esta al alcance del balon", tdist <= 1.9f,
                    "distancia ejecutor-balon = " + tdist.ToString("F2") + " celdas");

                Call(eng, "UpdateBallPossession");
                Check("T20.f El ejecutor toma la posesion", (bool)GetField(ball, "IsControlled"),
                    "IsControlled = " + GetField(ball, "IsControlled"));

                // ---------- b) El atacante la manda fuera: saque de arco ----------
                object eng2 = NewEngine();
                SetField(eng2, "selectedHomeIndex", 0);
                SetField(eng2, "selectedAwayIndex", 1);
                Call(eng2, "StartMatch");
                object ball2 = BallOf(eng2);
                object[] blue2 = BlueOf(eng2);
                SetField(ball2, "X", 112f);
                SetField(ball2, "Y", 12f);
                SetField(ball2, "LastKicker", blue2[2]); // lo mando el atacante
                Call(eng2, "CheckMatchBoundaries");
                Check("T20.g Si lo manda el atacante es SAQUE DE ARCO", MState(eng2) == "GoalKickReset",
                    "estado = " + MState(eng2));

                // ---------- c) Sin ultimo toque: saque de arco (prudente) ----------
                object eng3 = NewEngine();
                SetField(eng3, "selectedHomeIndex", 0);
                SetField(eng3, "selectedAwayIndex", 1);
                Call(eng3, "StartMatch");
                object ball3 = BallOf(eng3);
                SetField(ball3, "X", 112f);
                SetField(ball3, "Y", 30f);
                SetField(ball3, "LastKicker", null);
                Call(eng3, "CheckMatchBoundaries");
                Check("T20.h Balon sin toque claro = SAQUE DE ARCO", MState(eng3) == "GoalKickReset",
                    "estado = " + MState(eng3));

                // ---------- d) Corner para el rival en el lado izquierdo ----------
                object eng4 = NewEngine();
                SetField(eng4, "selectedHomeIndex", 0);
                SetField(eng4, "selectedAwayIndex", 1);
                Call(eng4, "StartMatch");
                object ball4 = BallOf(eng4);
                object[] blue4 = BlueOf(eng4);
                SetField(ball4, "X", 8f);
                SetField(ball4, "Y", 30f);
                SetField(ball4, "LastKicker", blue4[1]); // despeje del azul (defiende x=10)
                Call(eng4, "CheckMatchBoundaries");
                Check("T20.i Despeje azul por su fondo = corner del rival",
                    MState(eng4) == "CornerReset" && (int)GetField(eng4, "restartCornerTeam") == 2,
                    "estado = " + MState(eng4) + " equipo = " + GetField(eng4, "restartCornerTeam"));

                Call(eng4, "ResetToCorner");
                float b4x = (float)GetField(ball4, "X");
                float b4y = (float)GetField(ball4, "Y");
                Check("T20.j El corner del rival se coloca en la esquina izquierda",
                    b4x < 15f && (b4y < 8f || b4y > 32f),
                    string.Format("balon en ({0:F1}, {1:F1})", b4x, b4y));

                // ---------- e) De extremo a extremo en un partido real ----------
                // Los saques de fondo son raros (casi todo tiro va al arco), asi
                // que se juegan varios partidos con semilla hasta ver alguno.
                int corners = 0, goalKicks = 0, throwIns = 0;
                int matchesPlayed = 0;

                for (int seed = 0; seed < 8 && corners == 0; seed++)
                {
                    object eng5 = NewSeededEngine(4100 + seed);
                    SetField(eng5, "selectedHomeIndex", 0);
                    SetField(eng5, "selectedAwayIndex", 1);
                    SetField(eng5, "selectedDifficultyIndex", 1);
                    SetField(eng5, "selectedDurationIndex", 0);
                    Call(eng5, "StartMatch");
                    object ball5 = BallOf(eng5);
                    object[] blue5 = BlueOf(eng5);
                    matchesPlayed++;

                    string prevState = "";
                    for (int f = 0; f < 3600; f++)
                    {
                        DriveUser(eng5, ball5, blue5);
                        Call(eng5, "UpdateGame");

                        string st = MState(eng5);
                        if (st != prevState)
                        {
                            if (st == "CornerReset") corners++;
                            else if (st == "GoalKickReset") goalKicks++;
                            else if (st == "ThrowInReset") throwIns++;
                        }
                        prevState = st;
                    }
                }
                Console.WriteLine("  [INFO] en " + matchesPlayed + " partido(s) -> corner: " + corners +
                                  " | arco: " + goalKicks + " | banda: " + throwIns);
                Check("T20.k En partido real salen saques de esquina",
                    corners > 0 && (corners + goalKicks) > 0,
                    string.Format("corner={0} arco={1} banda={2} en {3} partido(s)",
                        corners, goalKicks, throwIns, matchesPlayed));
            }
            catch (Exception ex)
            {
                Check("T20 Saque de esquina", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // CAMBIO AUTOMATICO DE JUGADOR EN DEFENSA.
        // =====================================================================
        static void TestAutoSwitch()
        {
            Section("T21  Cambio automatico de jugador en defensa");
            try
            {
                object eng = NewSeededEngine(3000);
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 1);
                Call(eng, "StartMatch");
                object ball = BallOf(eng);
                object[] blue = BlueOf(eng);
                object[] red = RedOf(eng);

                // Escenario: el rival tiene el balon en el centro, un compañero
                // azul esta pegado y el controlado esta lejisimos.
                SetField(ball, "X", 90f);
                SetField(ball, "Y", 20f);
                SetField(ball, "Vx", 0f);
                SetField(ball, "Vy", 0f);
                SetField(ball, "IsControlled", true);

                for (int i = 0; i < blue.Length; i++) SetField(blue[i], "HasBall", false);
                for (int i = 0; i < red.Length; i++) SetField(red[i], "HasBall", false);

                SetField(red[3], "X", 90f);
                SetField(red[3], "Y", 20f);
                SetField(red[3], "HasBall", true);

                SetField(blue[1], "X", 60f); SetField(blue[1], "Y", 20f);
                SetField(blue[2], "X", 92f); SetField(blue[2], "Y", 20f);
                SetField(blue[3], "X", 70f); SetField(blue[3], "Y", 10f);
                SetField(blue[4], "X", 75f); SetField(blue[4], "Y", 30f);

                SetField(eng, "controlledIndex", 1);
                Call(eng, "UpdateControlledFlag");
                SetField(eng, "autoSwitchCooldown", 0);
                Call(eng, "UpdateAutoSwitch");

                Check("T21.a En defensa el cursor va al mejor colocado",
                    (int)GetField(eng, "controlledIndex") == 2,
                    "indice controlado = " + GetField(eng, "controlledIndex") + " (esperado 2)");

                // Con el balon en poder del usuario NO se toca el cursor.
                SetField(eng, "controlledIndex", 1);
                Call(eng, "UpdateControlledFlag");
                SetField(eng, "autoSwitchCooldown", 0);
                SetField(red[3], "HasBall", false);
                SetField(blue[2], "HasBall", true);
                Call(eng, "UpdateAutoSwitch");
                Check("T21.b Si atacamos no cambia el cursor",
                    (int)GetField(eng, "controlledIndex") == 1,
                    "indice controlado = " + GetField(eng, "controlledIndex") + " (esperado 1)");

                // Al portero no se le quita el control nunca.
                SetField(eng, "controlledIndex", 0);
                Call(eng, "UpdateControlledFlag");
                SetField(blue[2], "HasBall", false);
                SetField(red[3], "HasBall", true);
                SetField(eng, "autoSwitchCooldown", 0);
                Call(eng, "UpdateAutoSwitch");
                Check("T21.c Al portero no se le quita el control",
                    (int)GetField(eng, "controlledIndex") == 0,
                    "indice controlado = " + GetField(eng, "controlledIndex") + " (esperado 0)");

                // El cambio manual (Q) manda durante unos frames.
                SetField(eng, "controlledIndex", 3);
                Call(eng, "UpdateControlledFlag");
                SetField(eng, "autoSwitchCooldown", 15);
                Call(eng, "UpdateAutoSwitch");
                Check("T21.d El cambio manual tiene frames de gracia",
                    (int)GetField(eng, "controlledIndex") == 3,
                    "indice controlado = " + GetField(eng, "controlledIndex") + " (esperado 3)");

                // Un caso con el balon en movimiento: se anticipa, no se persigue.
                SetField(eng, "controlledIndex", 1);
                Call(eng, "UpdateControlledFlag");
                SetField(eng, "autoSwitchCooldown", 0);
                SetField(ball, "X", 80f);
                SetField(ball, "Y", 20f);
                SetField(ball, "Vx", 2f);
                SetField(ball, "Vy", 0f);
                SetField(ball, "IsControlled", false);   // balon en vuelo
                SetField(blue[1], "X", 60f); SetField(blue[1], "Y", 20f);
                SetField(blue[2], "X", 96f); SetField(blue[2], "Y", 20f);
                Call(eng, "UpdateAutoSwitch");
                Check("T21.e Con el balon en movimiento se anticipa y cambia",
                    (int)GetField(eng, "controlledIndex") == 2,
                    "indice controlado = " + GetField(eng, "controlledIndex") + " (esperado 2)");
            }
            catch (Exception ex)
            {
                Check("T21 Cambio automatico", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestGoalScoring()
        {
            Section("T07  Ciclo de gol, saque de banda y saque de arco");
            try
            {
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 3);
                SetField(eng, "selectedDurationIndex", 0);
                Call(eng, "StartMatch");

                object ball = BallOf(eng);
                SetField(ball, "X", 111f); SetField(ball, "Y", 20f);
                SetField(ball, "Vx", 0f); SetField(ball, "Vy", 0f); SetField(ball, "IsControlled", false);

                int h0 = Score(eng, "homeScore");
                Call(eng, "UpdateGame");
                int h1 = Score(eng, "homeScore");
                Check("T07.a El gol incrementa el marcador local", h1 == h0 + 1, string.Format("{0} -> {1}, estado={2}", h0, h1, MState(eng)));
                Check("T07.b Entra en celebracion de gol", MState(eng) == "GoalCelebration", "estado = " + MState(eng));

                SetField(eng, "bannerTimer", 0);
                Call(eng, "UpdateGame");
                Check("T07.c Tras la celebracion se reinicia el saque", MState(eng) == "Playing", "estado = " + MState(eng));

                SetField(ball, "X", 60f); SetField(ball, "Y", 2f);
                SetField(ball, "Vx", 0f); SetField(ball, "Vy", 0f); SetField(ball, "IsControlled", false);
                Call(eng, "UpdateGame");
                Check("T07.d Saque de banda detectado", MState(eng) == "ThrowInReset", "estado = " + MState(eng));
                SetField(eng, "bannerTimer", 0);
                Call(eng, "UpdateGame");
                Check("T07.e Reinicio tras saque de banda", MState(eng) == "Playing", "estado = " + MState(eng));

                SetField(ball, "X", 113f); SetField(ball, "Y", 35f);
                SetField(ball, "Vx", 0f); SetField(ball, "Vy", 0f); SetField(ball, "IsControlled", false);
                Call(eng, "UpdateGame");
                Check("T07.f Saque de arco detectado", MState(eng) == "GoalKickReset", "estado = " + MState(eng));
                SetField(eng, "bannerTimer", 0);
                Call(eng, "UpdateGame");
                Check("T07.g Reinicio tras saque de arco", MState(eng) == "Playing", "estado = " + MState(eng));

                // El saque de arco debe colocar el balon en el area correcta
                Check("T07.h Balon tras saque de arco dentro de la cancha",
                    (float)GetField(ball, "X") >= 5f && (float)GetField(ball, "X") <= 115f,
                    "X = " + ((float)GetField(ball, "X")).ToString("F1"));
            }
            catch (Exception ex)
            {
                Check("T07 Goles", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestPenaltyShootout()
        {
            Section("T08  Tanda de penales");
            try
            {
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 1);
                Call(eng, "StartMatch");

                object home = GetField(eng, "currentHomeTeam");
                object away = GetField(eng, "currentAwayTeam");
                object pen = Activator.CreateInstance(tPenalty, new object[] { home, away });
                SetField(eng, "penaltyShootout", pen);
                SetField(eng, "gameMode", GameModeState.PenaltyShootoutMode);

                string phase0 = GetField(pen, "Phase").ToString();
                Random rnd = new Random(12345);
                int errs = 0; string errMsg = "";
                for (int i = 0; i < 400; i++)
                {
                    try
                    {
                        Call(pen, "UpdateInput", rnd.Next(2) == 0, rnd.Next(2) == 0, rnd.Next(2) == 0,
                             rnd.Next(3) == 0, rnd.Next(3) == 0);
                        Call(pen, "Update");
                        Call(eng, "RenderFrame");
                    }
                    catch (Exception ex) { errs++; errMsg = ex.GetType().Name + ": " + ex.Message; break; }
                }
                string phase1 = GetField(pen, "Phase").ToString();
                int hp = (int)GetField(pen, "HomePenaltyScore");
                int ap = (int)GetField(pen, "AwayPenaltyScore");
                Check("T08.a Tanda de penales sin excepcion", errs == 0, errMsg.Length == 0 ? "400 frames con input aleatorio OK" : errMsg);
                Check("T08.b Marcador de penales consistente", hp >= 0 && ap >= 0, string.Format("{0} - {1} (fase {2} -> {3})", hp, ap, phase0, phase1));

                // El saque debe ser posible: un disparo debe generar un resultado
                object pen2 = Activator.CreateInstance(tPenalty, new object[] { home, away });
                int scored = 0;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    // mantener carga y soltar
                    for (int i = 0; i < 40; i++) { Call(pen2, "UpdateInput", false, false, false, true, false); Call(pen2, "Update"); }
                    Call(pen2, "UpdateInput", false, false, false, false, true);
                    for (int i = 0; i < 30; i++) Call(pen2, "Update");
                    scored += (int)GetField(pen2, "HomePenaltyScore");
                }
                Check("T08.c El usuario puede anotar en los penales", scored > 0, "goles del usuario tras 12 intentos: " + scored);
            }
            catch (Exception ex)
            {
                Check("T08 Penales", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestFuzzInput()
        {
            Section("T09  Fuzz de entradas del usuario (5 semillas x 250 frames)");
            int crashes = 0; string crashDetail = "";
            int[] seeds = { 1, 7, 42, 1337, 99999 };
            for (int s = 0; s < seeds.Length; s++)
            {
                Random rnd = new Random(seeds[s]);
                try
                {
                    object eng = NewEngine();
                    SetField(eng, "selectedHomeIndex", rnd.Next(4));
                    SetField(eng, "selectedAwayIndex", rnd.Next(4));
                    SetField(eng, "selectedDifficultyIndex", rnd.Next(4));
                    SetField(eng, "selectedDurationIndex", rnd.Next(3));
                    Call(eng, "StartMatch");

                    object[] blue = BlueOf(eng);
                    for (int f = 0; f < 250; f++)
                    {
                        int ctrl = (int)GetField(eng, "controlledIndex");
                        object p = blue[ctrl];
                        Call(p, "UpdateControlled", rnd.Next(3) == 0, rnd.Next(3) == 0, rnd.Next(3) == 0, rnd.Next(3) == 0, rnd.Next(2) == 0);

                        int action = rnd.Next(12);
                        if (action == 0) Call(eng, "SwitchCursorManual");
                        else if (action == 1) Call(eng, "ExecuteShortPass", p);
                        else if (action == 2) Call(eng, "ExecuteThroughBall", p);
                        else if (action == 3) Call(eng, "ExecuteCrossOrLongBall", p);
                        else if (action == 4) Call(eng, "ExecuteTackleOrPressure", p);
                        else if (action == 5) { Call(eng, "HandleShooting", true, false, false, p); Call(eng, "HandleShooting", false, rnd.Next(2) == 0, rnd.Next(2) == 0, p); }
                        else if (action == 6) { SetField(eng, "selectedDifficultyIndex", rnd.Next(4)); }
                        else if (action == 7) { SetField(eng, "bannerTimer", 0); }

                        Call(eng, "UpdateGame");
                        Call(eng, "RenderFrame");
                    }
                }
                catch (Exception ex)
                {
                    crashes++;
                    crashDetail = "semilla " + seeds[s] + ": " + ex.GetType().Name + ": " + ex.Message;
                    break;
                }
            }
            Check("T09.a Fuzz de entradas sin crashes", crashes == 0,
                crashDetail.Length == 0 ? "5 semillas x 250 frames OK" : crashDetail);

            try
            {
                object eng = NewEngine();
                for (int i = 0; i < 60; i++) Call(eng, "RenderMainMenu");
                Check("T09.b Renderizado repetido del menu", true, "60 renders OK");
            }
            catch (Exception ex)
            {
                Check("T09.b Renderizado repetido del menu", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        static void TestPerformance()
        {
            Section("T10  Rendimiento (presupuesto de 33.3 ms/frame a 30 FPS)");
            try
            {
                object eng = NewEngine();
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 3);
                SetField(eng, "selectedDurationIndex", 2);
                Call(eng, "StartMatch");

                Stopwatch sw = Stopwatch.StartNew();
                int N = 600;
                for (int i = 0; i < N; i++) { Call(eng, "UpdateGame"); Call(eng, "RenderFrame"); }
                sw.Stop();
                double ms = (double)sw.ElapsedMilliseconds / N;
                Check("T10.a UpdateGame + RenderFrame dentro del presupuesto", ms < 33.3,
                    string.Format("{0:F3} ms/frame -> {1:F0} FPS teoricos", ms, 1000.0 / ms));

                Stopwatch sw2 = Stopwatch.StartNew();
                for (int i = 0; i < N; i++) Call(eng, "UpdateGame");
                sw2.Stop();
                double ms2 = (double)sw2.ElapsedMilliseconds / N;
                Check("T10.b Solo simulacion", ms2 < 33.3, string.Format("{0:F3} ms/frame", ms2));
            }
            catch (Exception ex)
            {
                Check("T10 Rendimiento", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================
        // T22: render ANSI. Se valida el texto que se enviaria al terminal sin
        // escribirlo (Terminal.RenderToString), para que la suite no se llene
        // de secuencias de escape.
        // =====================================================================
        static int CountCursorMoves(string s)
        {
            int count = 0;
            for (int i = 0; i + 1 < s.Length; i++)
            {
                if (s[i] != '\u001B' || s[i + 1] != '[') continue;
                int j = i + 2;
                bool d1 = false;
                while (j < s.Length && char.IsDigit(s[j])) { j++; d1 = true; }
                if (!d1 || j >= s.Length || s[j] != ';') continue;
                j++;
                bool d2 = false;
                while (j < s.Length && char.IsDigit(s[j])) { j++; d2 = true; }
                if (d2 && j < s.Length && s[j] == 'H') count++;
            }
            return count;
        }

        static void TestTerminalRenderer()
        {
            Section("T22  Render ANSI multiplataforma (256 colores, diff por celda)");
            try
            {
                Check("T22.a La paleta traduce los 16 colores al cubo ANSI 6x6x6",
                    Palette.FromConsoleColor(ConsoleColor.Black) == 16 &&
                    Palette.FromConsoleColor(ConsoleColor.White) == 231 &&
                    Palette.FromConsoleColor(ConsoleColor.Red) == 196 &&
                    Palette.FromConsoleColor(ConsoleColor.DarkGreen) == Palette.GrassA,
                    "negro=16 blanco=231 rojo=196 cesped=" + Palette.GrassA);

                object eng = NewSeededEngine(7);
                SetField(eng, "selectedHomeIndex", 0);
                SetField(eng, "selectedAwayIndex", 1);
                SetField(eng, "selectedDifficultyIndex", 2);
                SetField(eng, "selectedDurationIndex", 2);
                Call(eng, "StartMatch");
                for (int i = 0; i < 40; i++) Call(eng, "UpdateGame");
                Call(eng, "RenderFrame");

                char[,] cur = (char[,])GetField(eng, "currentChars");
                int[,] curFg = (int[,])GetField(eng, "currentFg");
                int[,] curBg = (int[,])GetField(eng, "currentBg");
                char[,] prv = (char[,])GetField(eng, "prevChars");
                int[,] prvFg = (int[,])GetField(eng, "prevFg");
                int[,] prvBg = (int[,])GetField(eng, "prevBg");

                // Frame completo (los prev estan vacios)
                string frame1 = Terminal.RenderToString(cur, curFg, curBg, prv, prvFg, prvBg, 120, 40);

                bool formatOk = frame1.IndexOf("\u001B[38;5;") >= 0 &&
                                frame1.IndexOf(";48;5;", StringComparison.Ordinal) > 0 &&
                                frame1.IndexOf("\u001B[1;") >= 0;
                Check("T22.b Formato ANSI: cursor + color 256 (38;5;n / 48;5;n)",
                    formatOk, "longitud=" + frame1.Length + " bytes de texto");

                int moves1 = CountCursorMoves(frame1);
                Check("T22.c El diff agrupa tramos (no pinta celda a celda)",
                    moves1 > 0 && moves1 < 1200,
                    moves1 + " tramos para 4800 celdas");

                Check("T22.d Franjas de cesped: conviven los dos verdes",
                    frame1.IndexOf(";48;5;" + Palette.GrassA + "m") > 0 &&
                    frame1.IndexOf(";48;5;" + Palette.GrassB + "m") > 0,
                    "verdes ANSI " + Palette.GrassA + " y " + Palette.GrassB);

                // Segundo frame sin cambios: solo el reset, ninguna celda
                string frame2 = Terminal.RenderToString(cur, curFg, curBg, prv, prvFg, prvBg, 120, 40);
                Check("T22.e Un frame sin cambios no escribe ninguna celda",
                    CountCursorMoves(frame2) == 0,
                    "salida=[" + frame2.Replace("\u001B", "ESC") + "]");

                // Un unico pixel cambiado -> exactamente un tramo
                cur[60, 20] = 'Z';
                curFg[60, 20] = Palette.FromConsoleColor(ConsoleColor.Yellow);
                curBg[60, 20] = Palette.FromConsoleColor(ConsoleColor.Black);
                string frame3 = Terminal.RenderToString(cur, curFg, curBg, prv, prvFg, prvBg, 120, 40);
                Check("T22.f Un solo pixel cambiado emite un solo tramo",
                    CountCursorMoves(frame3) == 1 && frame3.IndexOf('Z') > 0,
                    "tramos=" + CountCursorMoves(frame3));

                // El estado prev queda sincronizado tras cada frame
                Check("T22.g El buffer prev queda sincronizado con el frame",
                    prv[60, 20] == 'Z' && prvFg[60, 20] == curFg[60, 20],
                    "prev[60,20]='" + prv[60, 20] + "'");

                // El juego real (30 fps) debe caber de sobra en un frame
                Stopwatch sw = Stopwatch.StartNew();
                for (int i = 0; i < 300; i++)
                {
                    cur[60, 20] = (i % 2 == 0) ? 'Z' : 'Y';
                    Terminal.RenderToString(cur, curFg, curBg, prv, prvFg, prvBg, 120, 40);
                }
                sw.Stop();
                double ms = (double)sw.ElapsedMilliseconds / 300.0;
                Check("T22.h Render ANSI dentro del presupuesto (33.3 ms)",
                    ms < 33.3, string.Format("{0:F3} ms/frame de construccion", ms));
            }
            catch (Exception ex)
            {
                Check("T22 Render ANSI", false, ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
