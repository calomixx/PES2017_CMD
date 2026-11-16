using System;

namespace PES2017_CMD
{
    public enum PlayerRole
    {
        Goalkeeper,
        Defender,
        Forward
    }

    public class Player
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Number { get; set; }
        public int TeamId { get; set; } // 1 = Blue (Barca), 2 = Red (Madrid)
        public PlayerRole Role { get; set; }

        public float X { get; set; }
        public float Y { get; set; }
        public float DirX { get; set; }
        public float DirY { get; set; }

        public float HomeX { get; set; }
        public float HomeY { get; set; }

        public float BaseSpeed { get; set; }
        public float SprintMultiplier { get; set; }
        public float TeamSpeedMultiplier { get; set; }
        public float TeamShotMultiplier { get; set; }

        public float Stamina { get; set; }
        public const float MaxStamina = 100f;

        public ConsoleColor JerseyColor { get; set; }
        public ConsoleColor AccentColor { get; set; }

        public bool HasBall { get; set; }
        public int KickCooldown { get; set; }
        public bool IsControlled { get; set; }
        public bool IsTargetOfPass { get; set; }

        public int AiTimer { get; set; }

        public Player(int id, string name, int number, int teamId, PlayerRole role, float homeX, float homeY,
                      ConsoleColor jerseyColor, ConsoleColor accentColor,
                      float speedMult = 1.0f, float shotMult = 1.0f)
        {
            Id = id;
            Name = name;
            Number = number;
            TeamId = teamId;
            Role = role;
            HomeX = homeX;
            HomeY = homeY;
            JerseyColor = jerseyColor;
            AccentColor = accentColor;
            TeamSpeedMultiplier = speedMult;
            TeamShotMultiplier = shotMult;

            float rawSpeed = (role == PlayerRole.Forward) ? 0.72f : ((role == PlayerRole.Defender) ? 0.68f : 0.60f);
            BaseSpeed = rawSpeed * speedMult;
            SprintMultiplier = 1.45f;
            Stamina = MaxStamina;

            ResetToHome();
        }

        public void ResetToHome()
        {
            X = HomeX;
            Y = HomeY;
            DirX = (TeamId == 1) ? 1f : -1f;
            DirY = 0f;
            HasBall = false;
            KickCooldown = 0;
            IsTargetOfPass = false;
            Stamina = MaxStamina;
            AiTimer = 0;
        }

        /// <summary>
        /// Factor de fatiga por resistencia. Con la energia al maximo el jugador
        /// rinde al 100%; agotado rinde al MinFatigueFactor.
        /// Antes la resistencia solo habilitaba el sprint: ahora el desgaste
        /// se nota SIEMPRE en la velocidad, que es lo que hace que la gestion
        /// de esfuerzo importe durante el partido.
        /// </summary>
        public const float MinFatigueFactor = 0.75f;

        public float GetFatigueFactor()
        {
            float t = Stamina / MaxStamina;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return MinFatigueFactor + (1f - MinFatigueFactor) * t;
        }

        public void UpdateControlled(bool moveUp, bool moveDown, bool moveLeft, bool moveRight, bool sprint)
        {
            if (KickCooldown > 0)
            {
                KickCooldown--;
            }

            float inputX = 0f;
            float inputY = 0f;

            if (moveUp) inputY -= 1f;
            if (moveDown) inputY += 1f;
            if (moveLeft) inputX -= 1f;
            if (moveRight) inputX += 1f;

            bool isMoving = (inputX != 0f || inputY != 0f);

            // Handle Sprint and Stamina
            bool isSprinting = false;
            if (sprint && isMoving && Stamina > 5f)
            {
                isSprinting = true;
                Stamina -= 0.85f;
                if (Stamina < 0f) Stamina = 0f;
            }
            else
            {
                // Regenerate stamina when not sprinting
                if (Stamina < MaxStamina)
                {
                    Stamina += 0.45f;
                    if (Stamina > MaxStamina) Stamina = MaxStamina;
                }
            }

            if (isMoving)
            {
                float length = (float)Math.Sqrt(inputX * inputX + inputY * inputY);
                inputX /= length;
                inputY /= length;

                DirX = inputX;
                DirY = inputY;

                float speed = BaseSpeed * GetFatigueFactor() * (isSprinting ? SprintMultiplier : 1.0f);

                X += inputX * speed;
                Y += inputY * (speed * 0.55f);
            }

            ClampToBounds();
        }

        public void MoveTowards(float targetX, float targetY, float speed)
        {
            float dx = targetX - X;
            float dy = targetY - Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);

            if (dist > 0.8f)
            {
                float moveX = dx / dist;
                float moveY = dy / dist;

                DirX = moveX;
                DirY = moveY;

                X += moveX * speed;
                Y += moveY * (speed * 0.55f);
                ClampToBounds();
            }
        }

        public void MoveWithDirection(float dirX, float dirY, float speed)
        {
            float length = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (length > 0.001f)
            {
                dirX /= length;
                dirY /= length;

                DirX = dirX;
                DirY = dirY;

                X += dirX * speed;
                Y += dirY * (speed * 0.55f);
                ClampToBounds();
            }
        }

        public void IntegrateAiMovement(float dirX, float dirY, bool sprint, float staminaDrainFactor = 1.0f)
        {
            float length = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (length > 0.001f)
            {
                dirX /= length;
                dirY /= length;

                DirX = dirX;
                DirY = dirY;

                float effectiveSpeed = BaseSpeed * GetFatigueFactor();
                if (sprint && Stamina > 10f)
                {
                    effectiveSpeed *= SprintMultiplier;
                    Stamina -= 0.65f * staminaDrainFactor;
                    if (Stamina < 0f) Stamina = 0f;
                }
                else
                {
                    if (Stamina < MaxStamina)
                    {
                        Stamina += 0.40f;
                        if (Stamina > MaxStamina) Stamina = MaxStamina;
                    }
                }

                X += dirX * effectiveSpeed;
                Y += dirY * (effectiveSpeed * 0.55f);
                ClampToBounds();
            }
            else
            {
                if (Stamina < MaxStamina)
                {
                    Stamina += 0.50f;
                    if (Stamina > MaxStamina) Stamina = MaxStamina;
                }
            }
        }

        public void ClampToBounds()
        {
            if (X < 6f) X = 6f;
            if (X > 114f) X = 114f;
            if (Y < 4f) Y = 4f;
            if (Y > 36f) Y = 36f;
        }

        public char GetGlyph()
        {
            if (Role == PlayerRole.Goalkeeper) return '1';

            if (Math.Abs(DirX) >= Math.Abs(DirY))
            {
                return DirX >= 0 ? '►' : '◄';
            }
            else
            {
                return DirY >= 0 ? '▼' : '▲';
            }
        }
    }
}
