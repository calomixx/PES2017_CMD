using System;

namespace PES2017_CMD
{
    public class Field
    {
        public const int Width = 120;
        public const int Height = 40;

        // Field boundaries
        public const int TopTouchline = 4;
        public const int BottomTouchline = 36;
        public const int LeftGoalLine = 10;
        public const int RightGoalLine = 110;
        public const int CenterX = 60;
        public const int CenterY = 20;

        // Goal dimensions
        public const int GoalTopY = 17;
        public const int GoalBottomY = 23;
        public const int LeftGoalBackX = 5;
        public const int RightGoalBackX = 115;

        // Penalty boxes (Áreas grandes)
        public const int LeftPenaltyBoxRightX = 28;
        public const int LeftPenaltyBoxTopY = 12;
        public const int LeftPenaltyBoxBottomY = 28;

        public const int RightPenaltyBoxLeftX = 92;
        public const int RightPenaltyBoxTopY = 12;
        public const int RightPenaltyBoxBottomY = 28;

        // 6-yard boxes (Áreas chicas)
        public const int LeftSixYardBoxRightX = 18;
        public const int LeftSixYardBoxTopY = 15;
        public const int LeftSixYardBoxBottomY = 25;

        public const int RightSixYardBoxLeftX = 102;
        public const int RightSixYardBoxTopY = 15;
        public const int RightSixYardBoxBottomY = 25;

        // Penalty spots
        public const int LeftPenaltySpotX = 22;
        public const int LeftPenaltySpotY = 20;
        public const int RightPenaltySpotX = 98;
        public const int RightPenaltySpotY = 20;

        public void Draw(GameEngine engine)
        {
            // 1. Stadium stands & surrounding track
            DrawStadiumEnvironment(engine);

            // 2. Pitch grass (striped cut lawn)
            DrawTurf(engine);

            // 3. Pitch lines & circles
            DrawLines(engine);

            // 4. Goals & Nets
            DrawGoals(engine);
        }

        private void DrawStadiumEnvironment(GameEngine engine)
        {
            // Spectator stands in row 2
            for (int x = 0; x < Width; x++)
            {
                ConsoleColor crowdColor = (x % 3 == 0) ? ConsoleColor.DarkBlue : ((x % 3 == 1) ? ConsoleColor.DarkRed : ConsoleColor.DarkYellow);
                char crowdChar = ((x % 2 == 0) ? '▒' : '░');
                engine.SetPixel(x, 2, crowdChar, crowdColor, ConsoleColor.Black);
            }

            // Outer pitch perimeter advertising boards
            engine.DrawText(12, 3, "KONAMI", ConsoleColor.White, ConsoleColor.DarkBlue);
            engine.DrawText(35, 3, "PRO EVOLUTION SOCCER 2017", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(75, 3, "CAMP NOU - EL CLASICO", ConsoleColor.Cyan, ConsoleColor.Black);
            engine.DrawText(103, 3, "KONAMI", ConsoleColor.White, ConsoleColor.DarkRed);

            // Lower advertising boards (row 37)
            engine.DrawText(14, 37, "PLAYSTATION", ConsoleColor.White, ConsoleColor.DarkBlue);
            engine.DrawText(45, 37, "WHERE LEGENDS ARE MADE", ConsoleColor.Yellow, ConsoleColor.Black);
            engine.DrawText(90, 37, "PES PRODUCTIONS", ConsoleColor.Green, ConsoleColor.Black);
        }

        private void DrawTurf(GameEngine engine)
        {
            for (int y = TopTouchline; y <= BottomTouchline; y++)
            {
                for (int x = LeftGoalLine; x <= RightGoalLine; x++)
                {
                    // Vertical alternating cut grass stripes (10 columns wide)
                    int stripe = (x - LeftGoalLine) / 10;
                    bool isLightStripe = (stripe % 2 == 1);

                    char grassChar = isLightStripe ? '·' : ' ';
                    ConsoleColor fg = ConsoleColor.Green;
                    ConsoleColor bg = ConsoleColor.DarkGreen;

                    engine.SetPixel(x, y, grassChar, fg, bg);
                }
            }
        }

        private void DrawLines(GameEngine engine)
        {
            ConsoleColor lineFg = ConsoleColor.White;
            ConsoleColor turfBg = ConsoleColor.DarkGreen;

            // Top and Bottom touchlines (Líneas de banda)
            for (int x = LeftGoalLine; x <= RightGoalLine; x++)
            {
                engine.SetPixel(x, TopTouchline, '─', lineFg, turfBg);
                engine.SetPixel(x, BottomTouchline, '─', lineFg, turfBg);
            }

            // Left and Right goal lines (Líneas de fondo)
            for (int y = TopTouchline; y <= BottomTouchline; y++)
            {
                // Left goal line (open at goal mouth)
                if (y < GoalTopY || y > GoalBottomY)
                {
                    engine.SetPixel(LeftGoalLine, y, '│', lineFg, turfBg);
                }
                else
                {
                    // Goal mouth threshold
                    engine.SetPixel(LeftGoalLine, y, '┆', ConsoleColor.Gray, turfBg);
                }

                // Right goal line (open at goal mouth)
                if (y < GoalTopY || y > GoalBottomY)
                {
                    engine.SetPixel(RightGoalLine, y, '│', lineFg, turfBg);
                }
                else
                {
                    // Goal mouth threshold
                    engine.SetPixel(RightGoalLine, y, '┆', ConsoleColor.Gray, turfBg);
                }
            }

            // Pitch corners
            engine.SetPixel(LeftGoalLine, TopTouchline, '┌', lineFg, turfBg);
            engine.SetPixel(RightGoalLine, TopTouchline, '┐', lineFg, turfBg);
            engine.SetPixel(LeftGoalLine, BottomTouchline, '└', lineFg, turfBg);
            engine.SetPixel(RightGoalLine, BottomTouchline, '┘', lineFg, turfBg);

            // Halfway line (Línea de mitad de cancha)
            for (int y = TopTouchline + 1; y < BottomTouchline; y++)
            {
                engine.SetPixel(CenterX, y, '│', lineFg, turfBg);
            }
            engine.SetPixel(CenterX, TopTouchline, '┬', lineFg, turfBg);
            engine.SetPixel(CenterX, BottomTouchline, '┴', lineFg, turfBg);

            // Center circle (Círculo central - aspect ratio corrected ellipse)
            for (int y = CenterY - 5; y <= CenterY + 5; y++)
            {
                for (int x = CenterX - 10; x <= CenterX + 10; x++)
                {
                    float dx = (x - CenterX) / 10.0f;
                    float dy = (y - CenterY) / 5.0f;
                    float distSq = dx * dx + dy * dy;

                    // Ring edge
                    if (distSq >= 0.80f && distSq <= 1.25f)
                    {
                        if (x != CenterX) // Keep halfway line clear
                        {
                            engine.SetPixel(x, y, '·', lineFg, turfBg);
                        }
                    }
                }
            }

            // Center spot (Punto central)
            engine.SetPixel(CenterX, CenterY, '●', lineFg, turfBg);

            // Left Penalty Box (Área Grande Izquierda)
            for (int x = LeftGoalLine; x <= LeftPenaltyBoxRightX; x++)
            {
                engine.SetPixel(x, LeftPenaltyBoxTopY, '─', lineFg, turfBg);
                engine.SetPixel(x, LeftPenaltyBoxBottomY, '─', lineFg, turfBg);
            }
            for (int y = LeftPenaltyBoxTopY; y <= LeftPenaltyBoxBottomY; y++)
            {
                engine.SetPixel(LeftPenaltyBoxRightX, y, '│', lineFg, turfBg);
            }
            engine.SetPixel(LeftPenaltyBoxRightX, LeftPenaltyBoxTopY, '┐', lineFg, turfBg);
            engine.SetPixel(LeftPenaltyBoxRightX, LeftPenaltyBoxBottomY, '┘', lineFg, turfBg);
            engine.SetPixel(LeftGoalLine, LeftPenaltyBoxTopY, '├', lineFg, turfBg);
            engine.SetPixel(LeftGoalLine, LeftPenaltyBoxBottomY, '├', lineFg, turfBg);

            // Left 6-Yard Box (Área Chica Izquierda)
            for (int x = LeftGoalLine; x <= LeftSixYardBoxRightX; x++)
            {
                engine.SetPixel(x, LeftSixYardBoxTopY, '─', lineFg, turfBg);
                engine.SetPixel(x, LeftSixYardBoxBottomY, '─', lineFg, turfBg);
            }
            for (int y = LeftSixYardBoxTopY; y <= LeftSixYardBoxBottomY; y++)
            {
                engine.SetPixel(LeftSixYardBoxRightX, y, '│', lineFg, turfBg);
            }
            engine.SetPixel(LeftSixYardBoxRightX, LeftSixYardBoxTopY, '┐', lineFg, turfBg);
            engine.SetPixel(LeftSixYardBoxRightX, LeftSixYardBoxBottomY, '┘', lineFg, turfBg);

            // Left Penalty Spot (Punto Penal Izquierdo)
            engine.SetPixel(LeftPenaltySpotX, LeftPenaltySpotY, '+', lineFg, turfBg);

            // Left Penalty Arc (Media luna)
            for (int y = LeftPenaltySpotY - 4; y <= LeftPenaltySpotY + 4; y++)
            {
                for (int x = LeftPenaltyBoxRightX; x <= LeftPenaltyBoxRightX + 4; x++)
                {
                    float dx = (x - LeftPenaltySpotX) / 8.0f;
                    float dy = (y - LeftPenaltySpotY) / 4.0f;
                    float distSq = dx * dx + dy * dy;
                    if (distSq >= 0.82f && distSq <= 1.25f && x > LeftPenaltyBoxRightX)
                    {
                        engine.SetPixel(x, y, '·', lineFg, turfBg);
                    }
                }
            }

            // Right Penalty Box (Área Grande Derecha)
            for (int x = RightPenaltyBoxLeftX; x <= RightGoalLine; x++)
            {
                engine.SetPixel(x, RightPenaltyBoxTopY, '─', lineFg, turfBg);
                engine.SetPixel(x, RightPenaltyBoxBottomY, '─', lineFg, turfBg);
            }
            for (int y = RightPenaltyBoxTopY; y <= RightPenaltyBoxBottomY; y++)
            {
                engine.SetPixel(RightPenaltyBoxLeftX, y, '│', lineFg, turfBg);
            }
            engine.SetPixel(RightPenaltyBoxLeftX, RightPenaltyBoxTopY, '┌', lineFg, turfBg);
            engine.SetPixel(RightPenaltyBoxLeftX, RightPenaltyBoxBottomY, '└', lineFg, turfBg);
            engine.SetPixel(RightGoalLine, RightPenaltyBoxTopY, '┤', lineFg, turfBg);
            engine.SetPixel(RightGoalLine, RightPenaltyBoxBottomY, '┤', lineFg, turfBg);

            // Right 6-Yard Box (Área Chica Derecha)
            for (int x = RightSixYardBoxLeftX; x <= RightGoalLine; x++)
            {
                engine.SetPixel(x, RightSixYardBoxTopY, '─', lineFg, turfBg);
                engine.SetPixel(x, RightSixYardBoxBottomY, '─', lineFg, turfBg);
            }
            for (int y = RightSixYardBoxTopY; y <= RightSixYardBoxBottomY; y++)
            {
                engine.SetPixel(RightSixYardBoxLeftX, y, '│', lineFg, turfBg);
            }
            engine.SetPixel(RightSixYardBoxLeftX, RightSixYardBoxTopY, '┌', lineFg, turfBg);
            engine.SetPixel(RightSixYardBoxLeftX, RightSixYardBoxBottomY, '└', lineFg, turfBg);

            // Right Penalty Spot (Punto Penal Derecho)
            engine.SetPixel(RightPenaltySpotX, RightPenaltySpotY, '+', lineFg, turfBg);

            // Right Penalty Arc (Media luna)
            for (int y = RightPenaltySpotY - 4; y <= RightPenaltySpotY + 4; y++)
            {
                for (int x = RightPenaltyBoxLeftX - 4; x <= RightPenaltyBoxLeftX; x++)
                {
                    float dx = (x - RightPenaltySpotX) / 8.0f;
                    float dy = (y - RightPenaltySpotY) / 4.0f;
                    float distSq = dx * dx + dy * dy;
                    if (distSq >= 0.82f && distSq <= 1.25f && x < RightPenaltyBoxLeftX)
                    {
                        engine.SetPixel(x, y, '·', lineFg, turfBg);
                    }
                }
            }

            // Corner Arcs
            engine.SetPixel(LeftGoalLine + 1, TopTouchline + 1, '╲', lineFg, turfBg);
            engine.SetPixel(RightGoalLine - 1, TopTouchline + 1, '╱', lineFg, turfBg);
            engine.SetPixel(LeftGoalLine + 1, BottomTouchline - 1, '╱', lineFg, turfBg);
            engine.SetPixel(RightGoalLine - 1, BottomTouchline - 1, '╲', lineFg, turfBg);
        }

        private void DrawGoals(GameEngine engine)
        {
            ConsoleColor postColor = ConsoleColor.White;
            ConsoleColor netColor = ConsoleColor.Gray;
            ConsoleColor netBg = ConsoleColor.DarkGreen;

            // Left Goal (Net depth: x 5 to 9, y 17 to 23)
            for (int y = GoalTopY; y <= GoalBottomY; y++)
            {
                for (int x = LeftGoalBackX; x < LeftGoalLine; x++)
                {
                    engine.SetPixel(x, y, '░', netColor, netBg);
                }
            }
            // Left net frame
            for (int x = LeftGoalBackX; x <= LeftGoalLine; x++)
            {
                engine.SetPixel(x, GoalTopY, '═', postColor, netBg);
                engine.SetPixel(x, GoalBottomY, '═', postColor, netBg);
            }
            for (int y = GoalTopY; y <= GoalBottomY; y++)
            {
                engine.SetPixel(LeftGoalBackX, y, '║', postColor, netBg);
            }
            engine.SetPixel(LeftGoalBackX, GoalTopY, '╔', postColor, netBg);
            engine.SetPixel(LeftGoalBackX, GoalBottomY, '╚', postColor, netBg);
            // Left Goal Posts
            engine.SetPixel(LeftGoalLine, GoalTopY, '╦', ConsoleColor.Yellow, netBg);
            engine.SetPixel(LeftGoalLine, GoalBottomY, '╩', ConsoleColor.Yellow, netBg);

            // Right Goal (Net depth: x 111 to 115, y 17 to 23)
            for (int y = GoalTopY; y <= GoalBottomY; y++)
            {
                for (int x = RightGoalLine + 1; x <= RightGoalBackX; x++)
                {
                    engine.SetPixel(x, y, '░', netColor, netBg);
                }
            }
            // Right net frame
            for (int x = RightGoalLine; x <= RightGoalBackX; x++)
            {
                engine.SetPixel(x, GoalTopY, '═', postColor, netBg);
                engine.SetPixel(x, GoalBottomY, '═', postColor, netBg);
            }
            for (int y = GoalTopY; y <= GoalBottomY; y++)
            {
                engine.SetPixel(RightGoalBackX, y, '║', postColor, netBg);
            }
            engine.SetPixel(RightGoalBackX, GoalTopY, '╗', postColor, netBg);
            engine.SetPixel(RightGoalBackX, GoalBottomY, '╝', postColor, netBg);
            // Right Goal Posts
            engine.SetPixel(RightGoalLine, GoalTopY, '╦', ConsoleColor.Yellow, netBg);
            engine.SetPixel(RightGoalLine, GoalBottomY, '╩', ConsoleColor.Yellow, netBg);
        }

        public bool CheckGoal(float ballX, float ballY, out int scoringTeam)
        {
            scoringTeam = 0;
            // Scored in Right Goal (FC Barcelona scores!)
            if (ballX >= 110.2f && ballX <= 115.0f && ballY >= 17.0f && ballY <= 23.0f)
            {
                scoringTeam = 1;
                return true;
            }
            // Scored in Left Goal (Real Madrid scores!)
            if (ballX <= 9.8f && ballX >= 5.0f && ballY >= 17.0f && ballY <= 23.0f)
            {
                scoringTeam = 2;
                return true;
            }
            return false;
        }

        public bool CheckTouchlineOut(float ballX, float ballY)
        {
            if (ballX >= 9.8f && ballX <= 110.2f)
            {
                if (ballY < 4.0f || ballY > 36.0f)
                {
                    return true;
                }
            }
            return false;
        }

        public bool CheckGoalLineOut(float ballX, float ballY, out int side)
        {
            side = 0;
            // Crosses endline outside the goal mouth
            if (ballY < 17.0f || ballY > 23.0f)
            {
                if (ballX < 9.8f)
                {
                    side = 1; // Left goal line
                    return true;
                }
                if (ballX > 110.2f)
                {
                    side = 2; // Right goal line
                    return true;
                }
            }
            return false;
        }

        public void HandleNetPhysics(Ball ball)
        {
            // Left net containment
            if (ball.X < 10.0f && ball.Y >= 17.0f && ball.Y <= 23.0f)
            {
                if (ball.X <= 5.8f) { ball.X = 5.8f; ball.Vx = -ball.Vx * 0.25f; }
                if (ball.Y <= 17.4f) { ball.Y = 17.4f; ball.Vy = -ball.Vy * 0.25f; }
                if (ball.Y >= 22.6f) { ball.Y = 22.6f; ball.Vy = -ball.Vy * 0.25f; }
            }
            // Right net containment
            if (ball.X > 110.0f && ball.Y >= 17.0f && ball.Y <= 23.0f)
            {
                if (ball.X >= 114.2f) { ball.X = 114.2f; ball.Vx = -ball.Vx * 0.25f; }
                if (ball.Y <= 17.4f) { ball.Y = 17.4f; ball.Vy = -ball.Vy * 0.25f; }
                if (ball.Y >= 22.6f) { ball.Y = 22.6f; ball.Vy = -ball.Vy * 0.25f; }
            }
        }

        public bool CheckPostCollision(Ball ball)
        {
            float[] postsX = { 10.0f, 10.0f, 110.0f, 110.0f };
            float[] postsY = { 17.0f, 23.0f, 17.0f, 23.0f };

            for (int i = 0; i < 4; i++)
            {
                float dx = ball.X - postsX[i];
                float dy = (ball.Y - postsY[i]) * 1.8f;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dist < 1.15f)
                {
                    ball.Vx = -ball.Vx * 0.70f;
                    ball.Vy = -ball.Vy * 0.70f;
                    ball.X += (dx / (dist + 0.001f)) * 0.5f;
                    ball.Y += (dy / (dist + 0.001f)) * 0.3f;
                    return true;
                }
            }
            return false;
        }
    }
}
