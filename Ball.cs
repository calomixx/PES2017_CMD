using System;

namespace PES2017_CMD
{
    public class Ball
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }
        public bool IsControlled { get; set; }

        public char Glyph { get; set; }
        public ConsoleColor Color { get; set; }
        public ConsoleColor BgColor { get; set; }

        public float PrevX { get; set; }
        public float PrevY { get; set; }

        public Player PassTarget { get; set; }
        public Player LastKicker { get; set; }

        public Ball(float startX, float startY)
        {
            Glyph = 'o';
            Color = ConsoleColor.White;
            BgColor = ConsoleColor.DarkGreen;
            Reset(startX, startY);
        }

        public void Reset(float newX, float newY)
        {
            X = newX;
            Y = newY;
            PrevX = newX;
            PrevY = newY;
            Vx = 0f;
            Vy = 0f;
            Spin = 0f;
            IsControlled = false;
            PassTarget = null;
            LastKicker = null;
        }

        /// <summary>
        /// Factor de compresion vertical del balon: las celdas de consola son
        /// ~2x mas altas que anchas, por lo que el desplazamiento en Y se
        /// comprime a la mitad. Debe coincidir con
        /// AIController.ASPECT_RATIO_Y_SPEED.
        /// </summary>
        public const float VerticalCompression = 0.55f;

        /// <summary>
        /// Convierte un desplazamiento vertical en celdas de consola al
        /// desplazamiento equivalente dentro del espacio comprimido en el que
        /// el balon realmente se mueve.
        /// Sin esta correccion, apuntar a un punto FIJO del campo (el arco)
        /// se desvia un 45% del error vertical: desde las bandas o desde
        /// arriba/abajo el disparo se va fuera del arco.
        /// </summary>
        public static float AimDeltaY(float deltaY)
        {
            return deltaY / VerticalCompression;
        }

        /// <summary>
        /// Efecto Magnus: giro del balon. Produce una desviacion PERPENDICULAR
        /// a la velocidad durante el vuelo. 0 = sin efecto.
        /// Positivo = curva a la derecha del sentido de avance.
        /// </summary>
        public float Spin { get; set; }

        /// <summary>
        /// Fuerza con la que el efecto Magnus desvía el balon por frame.
        /// Ajustado para que un golpe con el lateral del pie desvie ~1 celda
        /// en un disparo corto y varios en un disparo desde lejos: perceptible
        /// sin sacar el tiro fuera del arco.
        /// </summary>
        public const float SpinStrength = 0.060f;

        public void Kick(float dirX, float dirY, float power)
        {
            IsControlled = false;
            Spin = 0f;
            float length = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (length > 0.0001f)
            {
                dirX /= length;
                dirY /= length;
            }
            else
            {
                dirX = 1f;
                dirY = 0f;
            }

            // Aspect ratio compensation: console cells are ~2x taller than wide
            Vx = dirX * power;
            Vy = dirY * (power * VerticalCompression);
        }

        /// <summary>
        /// Aplica la desviacion por efecto Magnus sobre un par de velocidades.
        /// Se usa tanto en la simulacion real como en la prediccion, para que
        /// el portero anticipe la trayectoria curva igual que la real.
        /// </summary>
        private static void ApplySpin(float vx, float vy, float spin, out float newVx, out float newVy)
        {
            newVx = vx;
            newVy = vy;

            if (Math.Abs(spin) < 0.0005f) return;

            float speed = (float)Math.Sqrt(vx * vx + vy * vy);
            if (speed < 0.05f) return;

            // Vector unitario perpendicular a la velocidad
            float px = -vy / speed;
            float py = vx / speed;

            newVx = vx + px * spin * SpinStrength;
            newVy = vy + py * spin * SpinStrength;
        }

        public void Update()
        {
            PrevX = X;
            PrevY = Y;

            if (IsControlled)
            {
                return;
            }

            // Movement
            X += Vx;
            Y += Vy;

            // Efecto Magnus: el balon curva mientras vuela
            float spVx, spVy;
            ApplySpin(Vx, Vy, Spin, out spVx, out spVy);
            Vx = spVx;
            Vy = spVy;

            // Progressive friction deceleration
            float speed = (float)Math.Sqrt(Vx * Vx + Vy * Vy);
            if (speed > 0.005f)
            {
                // Dynamic turf resistance: less resistance while in flight, high friction when rolling slowly
                float friction = 0.940f;
                if (speed > 1.8f)
                {
                    friction = 0.965f;
                }
                else if (speed < 0.35f)
                {
                    friction = 0.880f;
                }

                Vx *= friction;
                Vy *= friction;

                // El giro se disipa junto con la velocidad
                Spin *= friction;

                if (speed < 0.035f)
                {
                    Vx = 0f;
                    Vy = 0f;
                    Spin = 0f;
                }
            }
            else
            {
                Vx = 0f;
                Vy = 0f;
            }
        }

        public float GetSpeed()
        {
            return (float)Math.Sqrt(Vx * Vx + Vy * Vy);
        }

        /// <summary>
        /// Anticipa la posición futura del balón tras N fotogramas integrando la
        /// MISMA función de fricción dinámica progresiva no lineal del update (Ball.Update):
        /// - 0.965 en velocidad alta (> 1.8)
        /// - 0.940 en velocidad media (0.35 .. 1.8)
        /// - 0.880 en velocidad baja (< 0.35)
        /// Devuelve la posición futura en coordenadas de campo con compresión vertical incluida.
        /// </summary>
        public Vector2D PredictBallPosition(int frames)
        {
            float fx, fy;
            PredictPosition(frames, out fx, out fy);
            return new Vector2D(fx, fy);
        }

        public void PredictPosition(int framesAhead, out float futureX, out float futureY)
        {
            futureX = X;
            futureY = Y;

            if (IsControlled || framesAhead <= 0)
            {
                return;
            }

            float simVx = Vx;
            float simVy = Vy;
            float simSpin = Spin;

            for (int i = 0; i < framesAhead; i++)
            {
                futureX += simVx;
                futureY += simVy;

                // Mismo efecto Magnus que en Update(): el portero debe
                // anticipar la trayectoria curva, no la recta.
                float spVx, spVy;
                ApplySpin(simVx, simVy, simSpin, out spVx, out spVy);
                simVx = spVx;
                simVy = spVy;

                float speed = (float)Math.Sqrt(simVx * simVx + simVy * simVy);
                if (speed > 0.005f)
                {
                    float friction = 0.940f;
                    if (speed > 1.8f)
                    {
                        friction = 0.965f;
                    }
                    else if (speed < 0.35f)
                    {
                        friction = 0.880f;
                    }

                    simVx *= friction;
                    simVy *= friction;
                    simSpin *= friction;

                    if (speed < 0.035f)
                    {
                        break;
                    }
                }
                else
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Proyecta la trayectoria paso a paso para calcular el punto exacto de intersección
        /// con la línea de gol, los frames de llegada y la velocidad residual tras la fricción.
        /// </summary>
        public bool PredictGoalLineIntersection(float goalLineX, out float intersectY, out int framesToLine, out float arrivalSpeed)
        {
            intersectY = 20.0f;
            framesToLine = 0;
            arrivalSpeed = 0f;

            if (IsControlled) return false;

            bool headingToLeft = (Vx < -0.15f && X > goalLineX);
            bool headingToRight = (Vx > 0.15f && X < goalLineX);
            if (!headingToLeft && !headingToRight) return false;

            float simX = X;
            float simY = Y;
            float simVx = Vx;
            float simVy = Vy;

            for (int f = 1; f <= 50; f++)
            {
                float prevX = simX;
                float prevY = simY;

                simX += simVx;
                simY += simVy;

                float speed = (float)Math.Sqrt(simVx * simVx + simVy * simVy);
                if (speed > 0.005f)
                {
                    float friction = 0.940f;
                    if (speed > 1.8f) friction = 0.965f;
                    else if (speed < 0.35f) friction = 0.880f;

                    simVx *= friction;
                    simVy *= friction;

                    if (speed < 0.035f)
                    {
                        simVx = 0f;
                        simVy = 0f;
                    }
                }

                bool crossed = (headingToLeft && prevX >= goalLineX && simX <= goalLineX) ||
                               (headingToRight && prevX <= goalLineX && simX >= goalLineX);

                if (crossed)
                {
                    float dxTotal = simX - prevX;
                    if (Math.Abs(dxTotal) > 0.0001f)
                    {
                        float t = (goalLineX - prevX) / dxTotal;
                        intersectY = prevY + (simY - prevY) * t;
                    }
                    else
                    {
                        intersectY = simY;
                    }

                    framesToLine = f;
                    arrivalSpeed = speed;
                    return true;
                }

                if (speed < 0.035f) break;
            }

            return false;
        }
    }
}
