using System;
using System.Collections.Generic;

namespace PES2017_CMD
{
    public enum PenaltyPhase
    {
        UserAiming,
        UserCharging,
        UserShotFlying,
        UserShotResult,
        AiPreparing,
        UserDivingChoice,
        AiShotFlying,
        AiShotResult,
        ChampionCelebration
    }

    public enum AimDirection
    {
        Left = 0,
        Center = 1,
        Right = 2
    }

    public class PenaltyShootout
    {
        private TeamData homeTeam;
        private TeamData awayTeam;
        private Random rand;

        public PenaltyPhase Phase { get; private set; }
        public int HomePenaltyScore { get; private set; }
        public int AwayPenaltyScore { get; private set; }

        public List<bool> HomeKicks { get; private set; }
        public List<bool> AwayKicks { get; private set; }

        public int CurrentRound { get; private set; }
        public bool IsFinished { get; private set; }
        public string WinnerName { get; private set; }

        // User Kicking state
        private AimDirection userAim;
        private float userPower;
        private float powerOscillator;
        private bool powerAscending;
        private AimDirection aiGkDive;
        private bool lastShotScored;
        private string outcomeMessage;

        // AI Kicking state
        private AimDirection aiAim;
        private AimDirection userGkDive;

        // Animation & Timing
        private float ballX;
        private float ballY;
        private float ballTargetX;
        private float ballTargetY;
        private int animationTimer;
        private int phaseTimer;

        public PenaltyShootout(TeamData home, TeamData away)
        {
            homeTeam = home;
            awayTeam = away;
            rand = new Random();

            HomePenaltyScore = 0;
            AwayPenaltyScore = 0;
            HomeKicks = new List<bool>();
            AwayKicks = new List<bool>();

            CurrentRound = 1;
            IsFinished = false;
            WinnerName = "";

            userAim = AimDirection.Center;
            userPower = 0f;
            powerOscillator = 0f;
            powerAscending = true;

            StartUserTurn();
        }

        private void StartUserTurn()
        {
            Phase = PenaltyPhase.UserAiming;
            userAim = AimDirection.Center;
            userPower = 0f;
            powerOscillator = 0.2f;
            powerAscending = true;
            ballX = 60f;
            ballY = 32f;
            phaseTimer = 0;
        }

        private void StartAiTurn()
        {
            Phase = PenaltyPhase.UserDivingChoice;
            userGkDive = AimDirection.Center;
            aiAim = (AimDirection)rand.Next(3);
            ballX = 60f;
            ballY = 32f;
            phaseTimer = 0;
        }

        public void UpdateInput(bool leftKey, bool rightKey, bool upKey, bool actionKey, bool actionKeyDown)
        {
            if (IsFinished)
            {
                return;
            }

            if (Phase == PenaltyPhase.UserAiming)
            {
                if (leftKey) userAim = AimDirection.Left;
                else if (rightKey) userAim = AimDirection.Right;
                else if (upKey) userAim = AimDirection.Center;

                if (actionKeyDown)
                {
                    Phase = PenaltyPhase.UserCharging;
                }
            }
            else if (Phase == PenaltyPhase.UserCharging)
            {
                // Oscillate power meter
                if (powerAscending)
                {
                    powerOscillator += 0.08f;
                    if (powerOscillator >= 1.0f)
                    {
                        powerOscillator = 1.0f;
                        powerAscending = false;
                    }
                }
                else
                {
                    powerOscillator -= 0.08f;
                    if (powerOscillator <= 0.2f)
                    {
                        powerOscillator = 0.2f;
                        powerAscending = true;
                    }
                }

                // Lock power on action key press or release
                if (actionKeyDown || !actionKey)
                {
                    userPower = powerOscillator;
                    ExecuteUserShot();
                }
            }
            else if (Phase == PenaltyPhase.UserDivingChoice)
            {
                if (leftKey) userGkDive = AimDirection.Left;
                else if (rightKey) userGkDive = AimDirection.Right;
                else if (upKey) userGkDive = AimDirection.Center;

                if (actionKeyDown)
                {
                    ExecuteAiShot();
                }
            }
        }

        private void ExecuteUserShot()
        {
            Phase = PenaltyPhase.UserShotFlying;
            animationTimer = 18;

            // Target coordinates on goal frame (Center is X=60, Y=14; Left is X=44, Right is X=76)
            if (userAim == AimDirection.Left) ballTargetX = 45f;
            else if (userAim == AimDirection.Right) ballTargetX = 75f;
            else ballTargetX = 60f;

            // Height based on power: low power = bottom, high power = top corner
            ballTargetY = 18f - (userPower * 6.0f);

            // AI Goalkeeper dives
            aiGkDive = (AimDirection)rand.Next(3);

            // Determine Goal vs Save
            bool gkGuessed = (aiGkDive == userAim);
            bool overHit = (userPower > 0.94f); // Over bar chance if 100% maxed

            if (overHit)
            {
                lastShotScored = false;
                outcomeMessage = "¡EL TIRO SE FUE POR ARRIBA DEL TRAVESAÑO!";
                ballTargetY = 8f;
            }
            else if (gkGuessed)
            {
                // Goalkeeper save chance (high power shots have slight chance to beat GK even if guessed)
                if (userPower > 0.80f && rand.Next(100) < 35)
                {
                    lastShotScored = true;
                    outcomeMessage = "¡POTENTE DISPARO QUE DOBLÓ LAS MANOS DEL PORTERO! ¡GOL!";
                }
                else
                {
                    lastShotScored = false;
                    outcomeMessage = "¡¡¡ATAJADA DEL PORTERO RIVAL!!!";
                }
            }
            else
            {
                lastShotScored = true;
                outcomeMessage = "¡¡¡GOOOOOOLAZO DE PENAL DE " + homeTeam.Name + "!!!";
            }
        }

        private void ExecuteAiShot()
        {
            Phase = PenaltyPhase.AiShotFlying;
            animationTimer = 18;

            if (aiAim == AimDirection.Left) ballTargetX = 45f;
            else if (aiAim == AimDirection.Right) ballTargetX = 75f;
            else ballTargetX = 60f;

            ballTargetY = 14f;

            bool userGuessed = (userGkDive == aiAim);
            if (userGuessed)
            {
                lastShotScored = false;
                outcomeMessage = "¡¡¡ATAJASTE EL PENAL DE FORMA HEROICA!!!";
            }
            else
            {
                lastShotScored = true;
                outcomeMessage = "¡GOL DE " + awayTeam.Name + "!";
            }
        }

        public void Update()
        {
            if (Phase == PenaltyPhase.UserShotFlying)
            {
                animationTimer--;
                float t = 1.0f - (animationTimer / 18.0f);
                ballX = 60f + (ballTargetX - 60f) * t;
                ballY = 32f + (ballTargetY - 32f) * t;

                if (animationTimer <= 0)
                {
                    Phase = PenaltyPhase.UserShotResult;
                    phaseTimer = 50;

                    if (lastShotScored) HomePenaltyScore++;
                    HomeKicks.Add(lastShotScored);
                    CheckShootoutStatus();
                }
            }
            else if (Phase == PenaltyPhase.UserShotResult)
            {
                phaseTimer--;
                if (phaseTimer <= 0)
                {
                    if (IsFinished)
                    {
                        Phase = PenaltyPhase.ChampionCelebration;
                    }
                    else
                    {
                        StartAiTurn();
                    }
                }
            }
            else if (Phase == PenaltyPhase.AiShotFlying)
            {
                animationTimer--;
                float t = 1.0f - (animationTimer / 18.0f);
                ballX = 60f + (ballTargetX - 60f) * t;
                ballY = 32f + (ballTargetY - 32f) * t;

                if (animationTimer <= 0)
                {
                    Phase = PenaltyPhase.AiShotResult;
                    phaseTimer = 50;

                    if (lastShotScored) AwayPenaltyScore++;
                    AwayKicks.Add(lastShotScored);
                    CurrentRound++;
                    CheckShootoutStatus();
                }
            }
            else if (Phase == PenaltyPhase.AiShotResult)
            {
                phaseTimer--;
                if (phaseTimer <= 0)
                {
                    if (IsFinished)
                    {
                        Phase = PenaltyPhase.ChampionCelebration;
                    }
                    else
                    {
                        StartUserTurn();
                    }
                }
            }
        }

        private void CheckShootoutStatus()
        {
            int hKicks = HomeKicks.Count;
            int aKicks = AwayKicks.Count;

            // In initial 5 kicks
            if (hKicks >= 5 && aKicks >= 5 && hKicks == aKicks)
            {
                if (HomePenaltyScore > AwayPenaltyScore)
                {
                    IsFinished = true;
                    WinnerName = homeTeam.Name;
                }
                else if (AwayPenaltyScore > HomePenaltyScore)
                {
                    IsFinished = true;
                    WinnerName = awayTeam.Name;
                }
                // If equal, Sudden Death continues round by round
            }
            else if (hKicks > 5 && aKicks == hKicks)
            {
                // Sudden death check
                if (HomePenaltyScore > AwayPenaltyScore)
                {
                    IsFinished = true;
                    WinnerName = homeTeam.Name;
                }
                else if (AwayPenaltyScore > HomePenaltyScore)
                {
                    IsFinished = true;
                    WinnerName = awayTeam.Name;
                }
            }
        }

        public void Draw(GameEngine engine)
        {
            // Background stadium turf
            engine.ClearBuffer(' ', ConsoleColor.White, ConsoleColor.DarkGreen);

            // Draw Big Penalty Goal Frame (Columns 36 to 84, Rows 8 to 22)
            int goalLeft = 36;
            int goalRight = 84;
            int goalTop = 9;
            int goalBottom = 22;

            // Net Mesh
            for (int y = goalTop; y <= goalBottom; y++)
            {
                for (int x = goalLeft; x <= goalRight; x++)
                {
                    engine.SetPixel(x, y, '░', ConsoleColor.Gray, ConsoleColor.DarkGreen);
                }
            }

            // Goal Posts and Crossbar
            for (int x = goalLeft; x <= goalRight; x++)
            {
                engine.SetPixel(x, goalTop, '═', ConsoleColor.White, ConsoleColor.DarkGreen);
            }
            for (int y = goalTop; y <= goalBottom; y++)
            {
                engine.SetPixel(goalLeft, y, '║', ConsoleColor.White, ConsoleColor.DarkGreen);
                engine.SetPixel(goalRight, y, '║', ConsoleColor.White, ConsoleColor.DarkGreen);
            }
            engine.SetPixel(goalLeft, goalTop, '╔', ConsoleColor.White, ConsoleColor.DarkGreen);
            engine.SetPixel(goalRight, goalTop, '╗', ConsoleColor.White, ConsoleColor.DarkGreen);

            // Penalty Spot
            engine.SetPixel(60, 32, '●', ConsoleColor.White, ConsoleColor.DarkGreen);

            // Goalkeeper position
            int gkX = 60;
            int gkY = 17;

            AimDirection activeGkDive = (Phase == PenaltyPhase.UserShotFlying || Phase == PenaltyPhase.UserShotResult)
                ? aiGkDive
                : userGkDive;

            if (Phase == PenaltyPhase.UserShotFlying || Phase == PenaltyPhase.UserShotResult ||
                Phase == PenaltyPhase.AiShotFlying || Phase == PenaltyPhase.AiShotResult)
            {
                if (activeGkDive == AimDirection.Left) { gkX = 46; gkY = 16; }
                else if (activeGkDive == AimDirection.Right) { gkX = 74; gkY = 16; }
            }

            ConsoleColor gkColor = (Phase == PenaltyPhase.UserAiming || Phase == PenaltyPhase.UserCharging || Phase == PenaltyPhase.UserShotFlying || Phase == PenaltyPhase.UserShotResult)
                ? awayTeam.SecondaryColor
                : homeTeam.SecondaryColor;

            engine.SetPixel(gkX, gkY, '1', gkColor, ConsoleColor.DarkGreen);
            engine.SetPixel(gkX - 1, gkY, '(', ConsoleColor.White, ConsoleColor.DarkGreen);
            engine.SetPixel(gkX + 1, gkY, ')', ConsoleColor.White, ConsoleColor.DarkGreen);

            // Draw Kicker (if before shot)
            if (Phase == PenaltyPhase.UserAiming || Phase == PenaltyPhase.UserCharging)
            {
                engine.SetPixel(60, 34, '▲', ConsoleColor.Yellow, ConsoleColor.DarkGreen);
                engine.DrawText(56, 35, homeTeam.StarPlayer, ConsoleColor.Yellow, ConsoleColor.Black);
            }
            else if (Phase == PenaltyPhase.UserDivingChoice)
            {
                engine.SetPixel(60, 34, '▲', awayTeam.PrimaryColor, ConsoleColor.DarkGreen);
                engine.DrawText(56, 35, awayTeam.StarPlayer, ConsoleColor.Red, ConsoleColor.Black);
            }

            // Draw Ball
            int bx = (int)Math.Round(ballX);
            int by = (int)Math.Round(ballY);
            engine.SetPixel(bx, by, 'o', ConsoleColor.White, ConsoleColor.DarkGreen);

            // Header Banner
            engine.DrawText(0, 0, new string(' ', 120), ConsoleColor.White, ConsoleColor.DarkBlue);
            engine.DrawText(38, 0, "★ ★ ★  TANDA DEFINITIVA DE PENALES PES 2017  ★ ★ ★", ConsoleColor.Yellow, ConsoleColor.DarkBlue);

            // Penalty Scoreboard Box
            DrawScoreboard(engine);

            // Context Prompts & Gauges
            DrawControlsAndGauges(engine);
        }

        private void DrawScoreboard(GameEngine engine)
        {
            // Home Score Row
            engine.DrawText(10, 2, string.Format("{0,-15} [{1}] ", homeTeam.Name, HomePenaltyScore), ConsoleColor.Cyan, ConsoleColor.Black);
            for (int i = 0; i < 5; i++)
            {
                char c = (i < HomeKicks.Count) ? (HomeKicks[i] ? '●' : '○') : '·';
                ConsoleColor col = (i < HomeKicks.Count) ? (HomeKicks[i] ? ConsoleColor.Green : ConsoleColor.Red) : ConsoleColor.Gray;
                engine.SetPixel(36 + (i * 3), 2, c, col, ConsoleColor.Black);
            }

            // Away Score Row
            engine.DrawText(65, 2, string.Format("{0,-15} [{1}] ", awayTeam.Name, AwayPenaltyScore), ConsoleColor.Red, ConsoleColor.Black);
            for (int i = 0; i < 5; i++)
            {
                char c = (i < AwayKicks.Count) ? (AwayKicks[i] ? '●' : '○') : '·';
                ConsoleColor col = (i < AwayKicks.Count) ? (AwayKicks[i] ? ConsoleColor.Green : ConsoleColor.Red) : ConsoleColor.Gray;
                engine.SetPixel(91 + (i * 3), 2, c, col, ConsoleColor.Black);
            }
        }

        private void DrawControlsAndGauges(GameEngine engine)
        {
            if (Phase == PenaltyPhase.UserAiming)
            {
                string dirStr = (userAim == AimDirection.Left) ? "[◄ IZQUIERDA]" : ((userAim == AimDirection.Right) ? "[► DERECHA]" : "[▲ CENTRO]");
                engine.DrawText(32, 37, "DIRECCIÓN: " + dirStr + "  (Usa Flechas ◄ ▲ ► para apuntar)", ConsoleColor.Yellow, ConsoleColor.Black);
                engine.DrawText(35, 38, "Presiona [ESPACIO / A] para empezar a cargar potencia", ConsoleColor.White, ConsoleColor.Black);
            }
            else if (Phase == PenaltyPhase.UserCharging)
            {
                int bars = (int)(powerOscillator * 15);
                string gauge = new string('█', bars) + new string('░', 15 - bars);
                ConsoleColor col = (bars > 12) ? ConsoleColor.Red : ((bars > 7) ? ConsoleColor.Yellow : ConsoleColor.Green);

                engine.DrawText(35, 37, "POTENCIA DE PENAL: [", ConsoleColor.White, ConsoleColor.Black);
                engine.DrawText(55, 37, gauge, col, ConsoleColor.Black);
                engine.DrawText(71, 37, string.Format("] {0:F0}%", powerOscillator * 100), ConsoleColor.White, ConsoleColor.Black);
                engine.DrawText(36, 38, "¡Presiona [ESPACIO / A] en el momento justo para disparar!", ConsoleColor.Cyan, ConsoleColor.Black);
            }
            else if (Phase == PenaltyPhase.UserDivingChoice)
            {
                string diveStr = (userGkDive == AimDirection.Left) ? "[◄ IZQUIERDA]" : ((userGkDive == AimDirection.Right) ? "[► DERECHA]" : "[▲ CENTRO]");
                engine.DrawText(26, 37, "ERES EL PORTERO: Elige a dónde tirarte: " + diveStr, ConsoleColor.Yellow, ConsoleColor.Black);
                engine.DrawText(28, 38, "Usa [◄ ▲ ►] y presiona [ESPACIO] para intentar detener el penal", ConsoleColor.White, ConsoleColor.Black);
            }
            else if (Phase == PenaltyPhase.UserShotResult || Phase == PenaltyPhase.AiShotResult)
            {
                ConsoleColor bannerCol = lastShotScored ? ConsoleColor.Green : ConsoleColor.Red;
                int startX = Math.Max(4, (120 - outcomeMessage.Length) / 2);
                engine.DrawText(startX, 37, outcomeMessage, bannerCol, ConsoleColor.Black);
            }
            else if (Phase == PenaltyPhase.ChampionCelebration)
            {
                DrawChampionBanner(engine);
            }
        }

        private void DrawChampionBanner(GameEngine engine)
        {
            int boxX = 20;
            int boxY = 10;
            int boxW = 80;
            int boxH = 15;

            for (int y = boxY; y < boxY + boxH; y++)
            {
                for (int x = boxX; x < boxX + boxW; x++)
                {
                    if (y == boxY || y == boxY + boxH - 1) engine.SetPixel(x, y, '═', ConsoleColor.Yellow, ConsoleColor.Black);
                    else if (x == boxX || x == boxX + boxW - 1) engine.SetPixel(x, y, '║', ConsoleColor.Yellow, ConsoleColor.Black);
                    else engine.SetPixel(x, y, ' ', ConsoleColor.Yellow, ConsoleColor.Black);
                }
            }

            engine.DrawText(boxX + 22, boxY + 2, "★ ★ ★   ¡ C A M P E Ó N !   ★ ★ ★", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 15, boxY + 4, "¡" + WinnerName + " GANA LA COPA PES 2017 EN PENALES!", ConsoleColor.White, ConsoleColor.Black);
            engine.DrawText(boxX + 25, boxY + 6, string.Format("Marcador Penales: {0} - {1}", HomePenaltyScore, AwayPenaltyScore), ConsoleColor.Cyan, ConsoleColor.Black);

            // ASCII Trophy
            engine.DrawText(boxX + 32, boxY + 8,  "   .-=========-.   ", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 32, boxY + 9,  "   \\'-=======-'/   ", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 32, boxY + 10, "   _|   PES   |_   ", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 32, boxY + 11, "  ((|  2017   |))  ", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 32, boxY + 12, "   \\|  COPA   |/   ", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(boxX + 32, boxY + 13, "    '========='    ", ConsoleColor.Yellow, ConsoleColor.Black);

            engine.DrawText(boxX + 22, boxY + 14, "Presiona [R] para reiniciar el partido", ConsoleColor.Gray, ConsoleColor.Black);
        }
    }
}
