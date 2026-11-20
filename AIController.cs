using System;

namespace PES2017_CMD
{
    // =========================================================================
    // 2. FSM POR JUGADOR (MÁQUINA DE ESTADOS FINITA TÁCTICA)
    // =========================================================================
    public enum PlayerAIFsmState
    {
        Positioning,   // Mantener forma, balancear zona y sostener bloque
        Press,         // Ir intensamente al portador / disputar balón (designado)
        Cover,         // Posicionarse en la sombra de cobertura entre portador y portería
        Mark,          // Seguir de cerca y cerrar línea de recepción de un rival
        Support,       // Fase ofensiva: desmarcarse a vértices de área o dar apoyo
        HoldLine,      // Volver a la línea defensiva cuando el balón se aleja
        Recover        // Repliegue veloz a posición base tras pérdida de posesión
    }

    // =========================================================================
    // ESTRUCTURA VECTORIAL 2D CON MÉTRICA VISUAL COMPENSADA (CMD 2:1)
    // =========================================================================
    public struct Vector2D
    {
        public float X;
        public float Y;

        public Vector2D(float x, float y)
        {
            X = x;
            Y = y;
        }

        // Regla de Oro: Métrica compensada isotrópica para consola CMD (caracteres 2:1)
        // distVisual(a, b) = sqrt(dx² + (dy * 1.8)²)
        public static float DistVisual(float x1, float y1, float x2, float y2)
        {
            float dx = x1 - x2;
            float dy = (y1 - y2) * AIController.ASPECT_RATIO_Y_DIST;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static float DistVisual(Vector2D a, Vector2D b)
        {
            return DistVisual(a.X, a.Y, b.X, b.Y);
        }

        public float LengthVisual()
        {
            return (float)Math.Sqrt(X * X + (Y * AIController.ASPECT_RATIO_Y_DIST) * (Y * AIController.ASPECT_RATIO_Y_DIST));
        }

        public static Vector2D operator +(Vector2D a, Vector2D b)
        {
            return new Vector2D(a.X + b.X, a.Y + b.Y);
        }

        public static Vector2D operator -(Vector2D a, Vector2D b)
        {
            return new Vector2D(a.X - b.X, a.Y - b.Y);
        }

        public static Vector2D operator *(Vector2D a, float scalar)
        {
            return new Vector2D(a.X * scalar, a.Y * scalar);
        }
    }

    // =========================================================================
    // CONTEXTO DE AGENTE INDIVIDUAL IA (MEMORIA Y ESTADO FSM)
    // =========================================================================
    public class AIPlayerContext
    {
        public PlayerAIFsmState FsmState;
        public float TargetX;
        public float TargetY;
        public float PerceivedTargetX;
        public float PerceivedTargetY;
        public int DecisionCooldown;
        public float NoiseX;
        public float NoiseY;
        public int TargetOpponentIndex;

        public AIPlayerContext()
        {
            Reset();
        }

        public void Reset()
        {
            FsmState = PlayerAIFsmState.Positioning;
            TargetX = 0f;
            TargetY = 0f;
            PerceivedTargetX = 0f;
            PerceivedTargetY = 0f;
            DecisionCooldown = 0;
            NoiseX = 0f;
            NoiseY = 0f;
            TargetOpponentIndex = -1;
        }
    }

    // =========================================================================
    // 6. CAPA DE COORDINACIÓN DE EQUIPO CON HISTÉRESIS
    // =========================================================================
    public class TeamCoordination
    {
        public int CurrentPresserIndex;
        public int PresserHysteresisTimer;
        public int CurrentCoverIndex;

        public TeamCoordination()
        {
            Reset();
        }

        public void Reset()
        {
            CurrentPresserIndex = -1;
            PresserHysteresisTimer = 0;
            CurrentCoverIndex = -1;
        }
    }

    // =========================================================================
    // CONTROLADOR PRINCIPAL DE INTELIGENCIA ARTIFICIAL (AIController)
    // =========================================================================
    public class AIController
    {
        // =====================================================================
        // CONSTANTES GLOBALES DE SIMULACIÓN Y COMPENSACIÓN ISOTRÓPICA
        // =====================================================================
        public const float ASPECT_RATIO_Y_DIST = 1.8f;      // Factor de corrección vertical en distancias euclidianas
        public const float ASPECT_RATIO_Y_SPEED = 0.55f;    // Factor de corrección vertical en integración de velocidad (Y * 0.55)

        public const float SEPARATION_RADIUS = 1.6f;        // Radio de repulsión entre compañeros (~1.5 celdas compensadas)
        public const float ARRIVE_SLOW_RADIUS = 3.5f;       // Radio de desaceleración para comportamiento Arrive
        public const float MAX_LINE_DRIFT = 15.0f;          // Desviación máxima permitida de la línea antes de forzar Recover

        public const int HYSTERESIS_MIN_FRAMES = 5;         // Límite inferior de retención de asignación de presión
        public const int HYSTERESIS_MAX_FRAMES = 10;        // Límite superior de retención de asignación de presión
        public const float HYSTERESIS_OVERRIDE_DIST = 3.2f;  // Ventaja de distancia compensada requerida para desbancar al presionador

        private const int BallHistoryCapacity = 32;

        // Estado interno
        private Random rand;
        private int frameCount;
        private int gkSaveCooldownBlue;
        private int gkSaveCooldownRed;

        // Búfer circular de percepción temporal del balón
        private Vector2D[] ballHistory;
        private int ballHistoryIndex;
        private int ballHistoryCount;

        // Contextos de agentes FSM individuales (Blue 0..4, Red 0..4)
        private AIPlayerContext[] blueContexts;
        private AIPlayerContext[] redContexts;

        // Capas de coordinación por equipo
        private TeamCoordination blueCoordination;
        private TeamCoordination redCoordination;

        // Configuración de dificultad y comentarios de atajadas
        public GameDifficulty Difficulty { get; set; }
        public DifficultyProfile BaseProfile { get; set; }
        public DifficultyProfile CurrentProfile { get; set; }
        public bool EnableDynamicDifficulty { get; set; }

        public string SaveMessage { get; private set; }
        public int SaveMessageTimer { get; set; }

        public AIController()
            : this(0)
        {
        }

        /// <summary>
        /// Crea el controlador con una semilla fija. Con seed = 0 el
        /// comportamiento es aleatorio (partida normal); con otra semilla el
        /// partido es reproducible, util para depurar y para las pruebas
        /// automaticas de regresion.
        /// </summary>
        public AIController(int seed)
        {
            rand = (seed == 0) ? new Random() : new Random(seed);
            frameCount = 0;
            gkSaveCooldownBlue = 0;
            gkSaveCooldownRed = 0;
            Difficulty = GameDifficulty.Normal;
            BaseProfile = DifficultyProfile.GetProfile(Difficulty);
            CurrentProfile = BaseProfile;
            EnableDynamicDifficulty = true;

            SaveMessage = "";
            SaveMessageTimer = 0;

            ballHistory = new Vector2D[BallHistoryCapacity];
            ballHistoryIndex = 0;
            ballHistoryCount = 0;

            blueContexts = new AIPlayerContext[5];
            redContexts = new AIPlayerContext[5];
            for (int i = 0; i < 5; i++)
            {
                blueContexts[i] = new AIPlayerContext();
                redContexts[i] = new AIPlayerContext();
            }

            blueCoordination = new TeamCoordination();
            redCoordination = new TeamCoordination();
        }

        public void SetDifficultyProfile(DifficultyProfile profile, GameDifficulty difficulty)
        {
            Difficulty = difficulty;
            BaseProfile = profile;
            CurrentProfile = profile;
        }

        public void Reset()
        {
            frameCount = 0;
            gkSaveCooldownBlue = 0;
            gkSaveCooldownRed = 0;
            SaveMessage = "";
            SaveMessageTimer = 0;
            ballHistoryIndex = 0;
            ballHistoryCount = 0;

            for (int i = 0; i < 5; i++)
            {
                blueContexts[i].Reset();
                redContexts[i].Reset();
            }
            blueCoordination.Reset();
            redCoordination.Reset();
        }

        // =========================================================================
        // MÉTODO PRINCIPAL DE ACTUALIZACIÓN A 30 FPS (Stopwatch ~33.3 ms/frame)
        // =========================================================================
        public void Update(Player[] blueTeam, Player[] redTeam, int controlledIndex, Ball ball, Field field, int homeScore = 0, int awayScore = 0)
        {
            frameCount++;
            if (gkSaveCooldownBlue > 0) gkSaveCooldownBlue--;
            if (gkSaveCooldownRed > 0) gkSaveCooldownRed--;
            if (SaveMessageTimer > 0) SaveMessageTimer--;

            // 1. Muestreo de percepción en búfer circular
            RecordBallSample(ball);

            // 2. Dificultad Dinámica opcional (Rubber-Banding suave según marcador)
            UpdateDynamicDifficulty(homeScore, awayScore);

            // 3. Determinar posesión
            Player ballCarrier = GetBallCarrier(blueTeam, redTeam, ball);
            bool bluePossession = (ballCarrier != null && ballCarrier.TeamId == 1);
            bool redPossession = (ballCarrier != null && ballCarrier.TeamId == 2);

            // 4. Actualización de Porteros (Patrullaje, Rush Out y Anticipación Balística)
            UpdateGoalkeepers(blueTeam, redTeam, ball, bluePossession, redPossession);

            // 5. Capa de Coordinación de Equipo (con Histéresis de 5 a 10 frames)
            int coordUpdateRate = Math.Max(1, CurrentProfile.teamworkUpdateFrames);
            if (frameCount % coordUpdateRate == 0)
            {
                UpdateTeamCoordination(redCoordination, redTeam, blueTeam, ball, redPossession);
                UpdateTeamCoordination(blueCoordination, blueTeam, redTeam, ball, bluePossession);
            }

            // 6. Actualización táctica del Equipo Rojo (IA rival completa)
            UpdateRedTeam(redTeam, blueTeam, ball, redPossession, ballCarrier);

            // 7. Actualización táctica de Compañeros Azules IA (sin controlledIndex)
            UpdateBlueTeammates(blueTeam, controlledIndex, redTeam, ball, bluePossession, ballCarrier);
        }

        // =========================================================================
        // 1. COMPORTAMIENTOS DE STEERING VECTORIAL (SUMA PONDERADA)
        // =========================================================================

        /// <summary>
        /// Seek: Vector normalizado directo hacia la coordenada objetivo.
        /// </summary>
        public static Vector2D SteeringSeek(float targetX, float targetY, float currentX, float currentY)
        {
            float dx = targetX - currentX;
            float dy = (targetY - currentY) * ASPECT_RATIO_Y_DIST;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);

            if (dist > 0.001f)
            {
                return new Vector2D(dx / dist, (dy / ASPECT_RATIO_Y_DIST) / dist);
            }
            return new Vector2D(0f, 0f);
        }

        /// <summary>
        /// Arrive: Vector hacia el objetivo modulado por distancia para aproximación suave.
        /// </summary>
        public static Vector2D SteeringArrive(float targetX, float targetY, float currentX, float currentY, float slowRadius)
        {
            float dx = targetX - currentX;
            float dy = (targetY - currentY) * ASPECT_RATIO_Y_DIST;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);

            if (dist > 0.001f)
            {
                float factor = Math.Min(1.0f, dist / Math.Max(0.1f, slowRadius));
                float normX = dx / dist;
                float normY = (dy / ASPECT_RATIO_Y_DIST) / dist;
                return new Vector2D(normX * factor, normY * factor);
            }
            return new Vector2D(0f, 0f);
        }

        /// <summary>
        /// 4. Separation: Evita que dos IA se apilen en el mismo vértice o sobre el balón (~1.5 celdas compensadas).
        /// </summary>
        public static Vector2D SteeringSeparation(Player self, Player[] teammates, float radius)
        {
            float sepX = 0f;
            float sepY = 0f;

            for (int i = 0; i < teammates.Length; i++)
            {
                Player t = teammates[i];
                if (t == self || t.Role == PlayerRole.Goalkeeper) continue;

                float dx = self.X - t.X;
                float dy = (self.Y - t.Y) * ASPECT_RATIO_Y_DIST;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);

                if (dist < radius && dist > 0.001f)
                {
                    float force = (radius - dist) / radius;
                    sepX += (dx / dist) * force;
                    sepY += ((dy / ASPECT_RATIO_Y_DIST) / dist) * force;
                }
            }

            return new Vector2D(sepX, sepY);
        }

        /// <summary>
        /// Cover: Vector que ubica al defensor en la sombra de cobertura entre el portador y su portería propia.
        /// </summary>
        public static Vector2D SteeringCover(Player presser, float goalX, float goalY, float currentX, float currentY, float sagDist, float lateralOffset)
        {
            float threatDx = goalX - presser.X;
            float threatDy = (goalY - presser.Y) * ASPECT_RATIO_Y_DIST;
            float threatLen = (float)Math.Sqrt(threatDx * threatDx + threatDy * threatDy);

            float coverTargetX = presser.X;
            float coverTargetY = presser.Y;

            if (threatLen > 0.001f)
            {
                coverTargetX += (threatDx / threatLen) * sagDist;
                coverTargetY += ((threatDy / ASPECT_RATIO_Y_DIST) / threatLen) * sagDist;
            }

            coverTargetY += lateralOffset;
            return SteeringSeek(coverTargetX, coverTargetY, currentX, currentY);
        }

        /// <summary>
        /// Intercept: Vector hacia la posición futura del balón considerando fricción no lineal de césped.
        /// </summary>
        public static Vector2D SteeringIntercept(Ball ball, int anticipationFrames, float currentX, float currentY)
        {
            Vector2D fut = (anticipationFrames > 0) ? ball.PredictBallPosition(anticipationFrames) : new Vector2D(ball.X, ball.Y);
            return SteeringSeek(fut.X, fut.Y, currentX, currentY);
        }

        /// <summary>
        /// 5. HoldLine: Fuerza elástica que devuelve al defensor a su línea base de formación para que no se derrita.
        /// </summary>
        public static Vector2D SteeringHoldLine(Vector2D anchor, float currentX, float currentY)
        {
            float hdx = anchor.X - currentX;
            float hdy = (anchor.Y - currentY) * ASPECT_RATIO_Y_DIST;
            float hDist = (float)Math.Sqrt(hdx * hdx + hdy * hdy);

            if (hDist > 0.001f)
            {
                return new Vector2D(hdx / hDist, (hdy / ASPECT_RATIO_Y_DIST) / hDist);
            }
            return new Vector2D(0f, 0f);
        }

        // =========================================================================
        // 6. CAPA DE COORDINACIÓN DE EQUIPO CON HISTÉRESIS (5 A 10 FRAMES)
        // =========================================================================
        private void UpdateTeamCoordination(TeamCoordination coord, Player[] team, Player[] oppTeam, Ball ball, bool hasPossession)
        {
            if (hasPossession)
            {
                coord.CurrentPresserIndex = -1;
                coord.CurrentCoverIndex = -1;
                coord.PresserHysteresisTimer = 0;
                return;
            }

            if (coord.PresserHysteresisTimer > 0)
            {
                coord.PresserHysteresisTimer--;
            }

            Vector2D perceivedBall = GetPerceivedBallPosition(CurrentProfile.reactionDelayFrames, CurrentProfile.perceptionNoise);
            Vector2D anticipatedBall = GetAnticipatedBallPosition(ball, CurrentProfile.anticipationFrames);

            // 1. Encontrar el candidato más idóneo a presionar con métrica compensada
            int bestPresserCandidate = -1;
            float bestDist = float.MaxValue;

            for (int i = 1; i < team.Length; i++)
            {
                Player p = team[i];
                float dist = Vector2D.DistVisual(p.X, p.Y, anticipatedBall.X, anticipatedBall.Y);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestPresserCandidate = i;
                }
            }

            // 2. Aplicar Histéresis: Mantener al presionador actual entre 5 y 10 frames
            if (coord.CurrentPresserIndex != -1 && coord.PresserHysteresisTimer > 0 && coord.CurrentPresserIndex < team.Length)
            {
                Player currentPresser = team[coord.CurrentPresserIndex];
                float currentDist = Vector2D.DistVisual(currentPresser.X, currentPresser.Y, perceivedBall.X, perceivedBall.Y);

                // Solo relevar si el nuevo candidato supera la ventaja de histéresis
                if (bestDist < currentDist - HYSTERESIS_OVERRIDE_DIST)
                {
                    coord.CurrentPresserIndex = bestPresserCandidate;
                    coord.PresserHysteresisTimer = rand.Next(HYSTERESIS_MIN_FRAMES, HYSTERESIS_MAX_FRAMES + 1);
                }
            }
            else
            {
                coord.CurrentPresserIndex = bestPresserCandidate;
                coord.PresserHysteresisTimer = rand.Next(HYSTERESIS_MIN_FRAMES, HYSTERESIS_MAX_FRAMES + 1);
            }

            // 3. Designar al segundo más cercano para Cobertura (Cover)
            int bestCoverCandidate = -1;
            float secondDist = float.MaxValue;

            for (int i = 1; i < team.Length; i++)
            {
                if (i == coord.CurrentPresserIndex) continue;
                Player p = team[i];
                float dist = Vector2D.DistVisual(p.X, p.Y, perceivedBall.X, perceivedBall.Y);
                if (dist < secondDist)
                {
                    secondDist = dist;
                    bestCoverCandidate = i;
                }
            }

            coord.CurrentCoverIndex = bestCoverCandidate;
        }

        // =========================================================================
        // 5. ANCLA DINÁMICA DE BLOQUE DEFENSIVO (HOLDLINE ANCHOR)
        // =========================================================================
        private Vector2D ComputeHoldLineAnchor(Player player, Ball ball, bool isRedTeam)
        {
            float ballX = ball.X;
            float anchorX;
            float anchorY = player.HomeY;

            if (isRedTeam)
            {
                // Red defiende meta en X = 108
                if (ballX < 45f)
                {
                    // Bloque Alto: el equipo sube hasta mediocampo
                    anchorX = (player.Role == PlayerRole.Defender) ? 72f : 50f;
                }
                else if (ballX < 80f)
                {
                    // Bloque Medio: contención ordenada
                    anchorX = (player.Role == PlayerRole.Defender) ? 84f : 66f;
                }
                else
                {
                    // Bloque Bajo: defensa compacta sobre frontal del área
                    anchorX = (player.Role == PlayerRole.Defender) ? 95f : 80f;
                }
            }
            else
            {
                // Blue defiende meta en X = 12
                if (ballX > 75f)
                {
                    anchorX = (player.Role == PlayerRole.Defender) ? 48f : 70f;
                }
                else if (ballX > 40f)
                {
                    anchorX = (player.Role == PlayerRole.Defender) ? 36f : 54f;
                }
                else
                {
                    anchorX = (player.Role == PlayerRole.Defender) ? 25f : 40f;
                }
            }

            return new Vector2D(anchorX, anchorY);
        }

        // =========================================================================
        // 2 & 3. FSM Y STEERING INTEGRADO DEL EQUIPO RIVAL (RED TEAM)
        // =========================================================================
        private void UpdateRedTeam(Player[] redTeam, Player[] blueTeam, Ball ball, bool redPossession, Player ballCarrier)
        {
            Vector2D perceivedBall = GetPerceivedBallPosition(CurrentProfile.reactionDelayFrames, CurrentProfile.perceptionNoise);

            if (!redPossession)
            {
                // -----------------------------------------------------------------
                // FASE DEFENSIVA: FSM, STEERING Y REGLA DE ORO DE VELOCIDAD
                // -----------------------------------------------------------------
                for (int i = 1; i < redTeam.Length; i++)
                {
                    Player rp = redTeam[i];
                    AIPlayerContext ctx = redContexts[i];
                    if (rp.KickCooldown > 0) rp.KickCooldown--;

                    Vector2D anchor = ComputeHoldLineAnchor(rp, ball, true);
                    float distToBall = Vector2D.DistVisual(rp.X, rp.Y, perceivedBall.X, perceivedBall.Y);

                    // -------------------------------------------------------------
                    // 2. FSM TRANSITIONS POR JUGADOR
                    // -------------------------------------------------------------
                    PlayerAIFsmState newState = PlayerAIFsmState.Positioning;

                    if (i == redCoordination.CurrentPresserIndex && distToBall < 34.0f)
                    {
                        // Positioning -> Press (con posible titubeo por decisionNoise)
                        if (rand.NextDouble() < CurrentProfile.decisionNoise)
                            newState = PlayerAIFsmState.Positioning;
                        else
                            newState = PlayerAIFsmState.Press;
                    }
                    else if (i == redCoordination.CurrentCoverIndex)
                    {
                        // Press -> Cover o Positioning -> Cover
                        newState = PlayerAIFsmState.Cover;
                    }
                    else if (distToBall > 25.0f)
                    {
                        // Cover -> HoldLine cuando el balón se aleja
                        newState = PlayerAIFsmState.HoldLine;
                    }
                    else
                    {
                        newState = PlayerAIFsmState.Positioning;
                    }

                    // Forzar Recover si el defensor fue arrastrado fuera de su línea (> MAX_LINE_DRIFT)
                    float lineDrift = Math.Abs(rp.X - anchor.X);
                    if (lineDrift > MAX_LINE_DRIFT && newState != PlayerAIFsmState.Press)
                    {
                        newState = PlayerAIFsmState.Recover;
                    }

                    ctx.FsmState = newState;

                    // -------------------------------------------------------------
                    // 1. STEERING POR SUMA PONDERADA: W1..W6
                    // -------------------------------------------------------------
                    float wSeek = 0f;
                    float wArrive = 0f;
                    float wSep = 1.0f;
                    float wCover = 0f;
                    float wIntercept = 0f;
                    float wHold = 0f;
                    bool sprint = false;

                    Vector2D targetPos = anchor;
                    Vector2D anticipatedBall = GetAnticipatedBallPosition(ball, CurrentProfile.anticipationFrames);

                    if (ctx.FsmState == PlayerAIFsmState.Press)
                    {
                        // Si el balón rueda con velocidad (> 0.35), interceptar la posición futura calculada
                        targetPos = (ball.GetSpeed() > 0.35f) ? anticipatedBall : perceivedBall;
                        wSeek = CurrentProfile.pressAggression;
                        wIntercept = CurrentProfile.pressAggression * 0.90f;
                        wSep = 0.35f;
                        wHold = 0.05f;
                        sprint = true;

                        // Entrada al entrar dentro del radio de intercepción
                        if (distToBall <= CurrentProfile.interceptionRadius && rp.KickCooldown <= 0)
                        {
                            if (rand.NextDouble() >= CurrentProfile.decisionNoise)
                            {
                                // Robo de posesión: el balón pasa a ser EXCLUSIVAMENTE
                                // de este jugador. Si no se limpian las banderas
                                // anteriores, varios jugadores quedan con
                                // HasBall == true a la vez y GetBallCarrier()
                                // sigue creyendo que el balón lo tiene un jugador
                                // que ya lo perdió (el equipo juega en la fase
                                // equivocada y el balón se queda clavado).
                                SetExclusiveBallOwner(blueTeam, redTeam, rp);
                                ball.IsControlled = true;
                                rp.KickCooldown = 18;
                            }
                        }
                    }
                    else if (ctx.FsmState == PlayerAIFsmState.Cover)
                    {
                        Player presser = redTeam[Math.Max(1, redCoordination.CurrentPresserIndex)];
                        wCover = CurrentProfile.coverQuality * 1.10f;
                        wSep = 0.85f;
                        wHold = 0.45f;
                        targetPos = new Vector2D(presser.X, presser.Y);
                    }
                    else if (ctx.FsmState == PlayerAIFsmState.HoldLine || ctx.FsmState == PlayerAIFsmState.Recover)
                    {
                        targetPos = anchor;
                        wHold = 1.30f;
                        wArrive = 0.45f;
                        wSep = 0.95f;
                        sprint = (ctx.FsmState == PlayerAIFsmState.Recover);
                    }
                    else // Positioning / Mark
                    {
                        int oppIdx = (i == 3) ? 3 : 4;
                        if (oppIdx < blueTeam.Length)
                        {
                            Player opp = blueTeam[oppIdx];
                            targetPos = new Vector2D(perceivedBall.X + (opp.X - perceivedBall.X) * 0.55f,
                                                     perceivedBall.Y + (opp.Y - perceivedBall.Y) * 0.55f);
                        }
                        else
                        {
                            targetPos = anchor;
                        }

                        wSeek = CurrentProfile.passLaneAwareness * 0.70f;
                        wHold = 0.75f;
                        wSep = 1.0f;
                    }

                    // Suma ponderada de fuerzas de steering
                    Vector2D fSeek = (wSeek > 0f) ? SteeringSeek(targetPos.X, targetPos.Y, rp.X, rp.Y) : new Vector2D(0, 0);
                    Vector2D fArrive = (wArrive > 0f) ? SteeringArrive(targetPos.X, targetPos.Y, rp.X, rp.Y, ARRIVE_SLOW_RADIUS) : new Vector2D(0, 0);
                    Vector2D fSep = (wSep > 0f) ? SteeringSeparation(rp, redTeam, SEPARATION_RADIUS) : new Vector2D(0, 0);
                    Vector2D fCover = (wCover > 0f) ? SteeringCover(redTeam[Math.Max(1, redCoordination.CurrentPresserIndex)], 108f, 20f, rp.X, rp.Y, 5.5f, (rp.HomeY < 20f ? -2.2f : 2.2f)) : new Vector2D(0, 0);
                    Vector2D fIntercept = (wIntercept > 0f) ? SteeringIntercept(ball, CurrentProfile.anticipationFrames, rp.X, rp.Y) : new Vector2D(0, 0);
                    Vector2D fHold = (wHold > 0f) ? SteeringHoldLine(anchor, rp.X, rp.Y) : new Vector2D(0, 0);

                    Vector2D desired = (fSeek * wSeek) + (fArrive * wArrive) + (fSep * wSep) +
                                       (fCover * wCover) + (fIntercept * wIntercept) + (fHold * wHold);

                    // 3. INTEGRACIÓN CON MÉTRICA COMPENSADA (Y * 0.55) Y STAMINA
                    IntegratePlayerMotion(rp, desired.X, desired.Y, sprint, CurrentProfile.staminaDrainFactor);
                }
            }
            else
            {
                // -----------------------------------------------------------------
                // FASE OFENSIVA (RED CON BALÓN)
                // -----------------------------------------------------------------
                for (int i = 1; i < redTeam.Length; i++)
                {
                    Player rp = redTeam[i];
                    AIPlayerContext ctx = redContexts[i];
                    if (rp.KickCooldown > 0) rp.KickCooldown--;

                    if (rp == ballCarrier)
                    {
                        float goalX = 10.0f; // Arco azul objetivo

                        // 1. DISPARAR al borde del área
                        if (rp.X <= 34.0f && rp.X >= 12.0f && rp.KickCooldown <= 0)
                        {
                            float targetY = (rand.Next(2) == 0) ? 18.2f : 21.8f;
                            if (CurrentProfile.perceptionNoise > 0.01f)
                            {
                                targetY += (float)(rand.NextDouble() * 2.0 - 1.0) * CurrentProfile.perceptionNoise;
                            }

                            float shootDx = goalX - rp.X;
                            // Correccion de punteria: el balon se mueve con Y comprimida
                            // (x ASPECT_RATIO_Y_SPEED), por lo que el desplazamiento
                            // vertical se corrige para que el disparo llegue al arco.
                            float shootDy = Ball.AimDeltaY(targetY - rp.Y);
                            float power = 2.45f * rp.TeamShotMultiplier;

                            ball.Kick(shootDx, shootDy, power);
                            ball.LastKicker = rp;

                            // Efecto: la IA tambien busca el gol con curva, y no
                            // siempre con el pie plano.
                            ball.Spin = (float)(rand.NextDouble() * 1.4 - 0.7);

                            rp.HasBall = false;
                            ball.IsControlled = false;
                            rp.KickCooldown = 26;
                            continue;
                        }

                        // 2. PASAR si está marcado de cerca
                        float closestOppDist = float.MaxValue;
                        for (int b = 0; b < blueTeam.Length; b++)
                        {
                            float d = Vector2D.DistVisual(blueTeam[b].X, blueTeam[b].Y, rp.X, rp.Y);
                            if (d < closestOppDist) closestOppDist = d;
                        }

                        if (closestOppDist < 5.5f && rp.X > 34.0f && rp.KickCooldown <= 0)
                        {
                            Player openTeammate = FindOpenRedTeammate(redTeam, rp, blueTeam, CurrentProfile.decisionNoise);
                            if (openTeammate != null)
                            {
                                float pdx = openTeammate.X - rp.X;
                                float pdy = openTeammate.Y - rp.Y;
                                float pdist = (float)Math.Sqrt(pdx * pdx + pdy * pdy);

                                if (pdist > 0.001f)
                                {
                                    ball.Kick(pdx / pdist, pdy / pdist, 2.10f * rp.TeamShotMultiplier);
                                    ball.LastKicker = rp;
                                    rp.HasBall = false;
                                    ball.IsControlled = false;
                                    rp.KickCooldown = 22;
                                    openTeammate.IsTargetOfPass = true;
                                    continue;
                                }
                            }
                        }

                        // 3. CONDUCIR hacia el marco rival
                        // Con el balon en los pies se corre (sprinter) hacia el arco:
                        // a velocidad de paseo el portador siempre es mas lento que
                        // el presionador y nunca llega a la zona de tiro.
                        float driveDirX = -1.0f;
                        float driveDirY = (rp.Y < 18f) ? 0.25f : ((rp.Y > 22f) ? -0.25f : 0f);
                        IntegratePlayerMotion(rp, driveDirX, driveDirY, true, CurrentProfile.staminaDrainFactor);
                    }
                    else
                    {
                        // Support: Desmarques ofensivos sin balón
                        ctx.FsmState = PlayerAIFsmState.Support;

                        if (rp.IsTargetOfPass)
                        {
                            Vector2D pred = GetAnticipatedBallPosition(ball, Math.Max(2, CurrentProfile.anticipationFrames));
                            IntegratePlayerMotion(rp, pred.X - rp.X, pred.Y - rp.Y, true, CurrentProfile.staminaDrainFactor);
                            if (Vector2D.DistVisual(rp.X, rp.Y, ball.X, ball.Y) < 2.0f)
                            {
                                rp.IsTargetOfPass = false;
                            }
                        }
                        else if (rp.Role == PlayerRole.Forward)
                        {
                            // Atacantes buscan vértices del área rival con separación
                            float attackX = Math.Max(18f, rp.X - 0.45f);
                            float channelY = (rp.Id == 8) ? 14f : 26f;
                            float attackY = channelY + (float)Math.Sin(frameCount * 0.07f) * 2.5f;

                            Vector2D fSeek = SteeringSeek(attackX, attackY, rp.X, rp.Y);
                            Vector2D fSep = SteeringSeparation(rp, redTeam, SEPARATION_RADIUS);
                            Vector2D desired = (fSeek * 0.90f) + (fSep * 1.10f);

                            IntegratePlayerMotion(rp, desired.X, desired.Y, false, CurrentProfile.staminaDrainFactor);
                        }
                        else
                        {
                            // Defensas suben al mediocampo
                            float supportX = Math.Max(64f, ball.X + 16f);
                            float supportY = rp.HomeY;

                            Vector2D fSeek = SteeringSeek(supportX, supportY, rp.X, rp.Y);
                            Vector2D fSep = SteeringSeparation(rp, redTeam, SEPARATION_RADIUS);
                            Vector2D desired = (fSeek * 0.80f) + (fSep * 0.90f);

                            IntegratePlayerMotion(rp, desired.X, desired.Y, false, CurrentProfile.staminaDrainFactor);
                        }
                    }
                }
            }
        }

        // =========================================================================
        // COMPAÑEROS AZULES IA (BLUE TEAM: 1..4 sin controlledIndex)
        // =========================================================================
        private void UpdateBlueTeammates(Player[] blueTeam, int controlledIndex, Player[] redTeam, Ball ball, bool bluePossession, Player ballCarrier)
        {
            Vector2D perceivedBall = GetPerceivedBallPosition(0, 0f); // Percepción directa limpia para compañeros
            Vector2D anticipatedBall = GetAnticipatedBallPosition(ball, 5);

            for (int i = 1; i < blueTeam.Length; i++)
            {
                if (i == controlledIndex) continue;
                Player teammate = blueTeam[i];
                AIPlayerContext ctx = blueContexts[i];
                if (teammate.KickCooldown > 0) teammate.KickCooldown--;

                Vector2D anchor = ComputeHoldLineAnchor(teammate, ball, false);

                if (teammate.IsTargetOfPass)
                {
                    IntegratePlayerMotion(teammate, anticipatedBall.X - teammate.X, anticipatedBall.Y - teammate.Y, true, 1.0f);
                    if (Vector2D.DistVisual(teammate.X, teammate.Y, ball.X, ball.Y) < 2.0f)
                    {
                        teammate.IsTargetOfPass = false;
                    }
                    continue;
                }

                if (bluePossession)
                {
                    ctx.FsmState = PlayerAIFsmState.Support;

                    if (teammate.Role == PlayerRole.Forward)
                    {
                        // Desmarques a los vértices de ataque rival
                        float targetX = Math.Min(102f, Math.Max(ball.X + 11f, 85f));
                        float targetY = (teammate.Id == 3)
                            ? 13.5f + (float)Math.Sin(frameCount * 0.08f) * 2.5f
                            : 26.5f + (float)Math.Cos(frameCount * 0.08f) * 2.5f;

                        Vector2D fSeek = SteeringSeek(targetX, targetY, teammate.X, teammate.Y);
                        Vector2D fSep = SteeringSeparation(teammate, blueTeam, SEPARATION_RADIUS);
                        Vector2D desired = (fSeek * 0.95f) + (fSep * 1.15f);

                        IntegratePlayerMotion(teammate, desired.X, desired.Y, false, 1.0f);
                    }
                    else
                    {
                        // Defensas suben al mediocampo
                        float midX = Math.Min(58f, Math.Max(42f, ball.X * 0.68f));
                        float midY = teammate.HomeY;

                        Vector2D fSeek = SteeringSeek(midX, midY, teammate.X, teammate.Y);
                        Vector2D fSep = SteeringSeparation(teammate, blueTeam, SEPARATION_RADIUS);
                        Vector2D fHold = SteeringHoldLine(anchor, teammate.X, teammate.Y);
                        Vector2D desired = (fSeek * 0.85f) + (fSep * 0.90f) + (fHold * 0.35f);

                        IntegratePlayerMotion(teammate, desired.X, desired.Y, false, 1.0f);
                    }
                }
                else
                {
                    float distToBall = Vector2D.DistVisual(teammate.X, teammate.Y, perceivedBall.X, perceivedBall.Y);

                    if (i == blueCoordination.CurrentPresserIndex && distToBall < 30.0f)
                    {
                        ctx.FsmState = PlayerAIFsmState.Press;
                    }
                    else if (distToBall > 24.0f)
                    {
                        ctx.FsmState = PlayerAIFsmState.HoldLine;
                    }
                    else
                    {
                        ctx.FsmState = PlayerAIFsmState.Positioning;
                    }

                    Vector2D targetPos = anchor;
                    float wSeek = 0f;
                    float wHold = 0.70f;
                    bool sprint = false;

                    if (ctx.FsmState == PlayerAIFsmState.Press)
                    {
                        targetPos = anticipatedBall;
                        wSeek = 1.0f;
                        wHold = 0.12f;
                        sprint = true;

                        if (distToBall <= 2.2f && teammate.KickCooldown <= 0)
                        {
                            ball.Kick(1.0f, (teammate.Y > 20f ? -0.3f : 0.3f), 2.15f);
                            ball.LastKicker = teammate;
                            teammate.KickCooldown = 20;
                        }
                    }

                    Vector2D fSeek = (wSeek > 0f) ? SteeringSeek(targetPos.X, targetPos.Y, teammate.X, teammate.Y) : new Vector2D(0, 0);
                    Vector2D fSep = SteeringSeparation(teammate, blueTeam, SEPARATION_RADIUS);
                    Vector2D fHold = (wHold > 0f) ? SteeringHoldLine(anchor, teammate.X, teammate.Y) : new Vector2D(0, 0);
                    Vector2D desired = (fSeek * wSeek) + (fSep * 1.0f) + (fHold * wHold);

                    IntegratePlayerMotion(teammate, desired.X, desired.Y, sprint, 1.0f);
                }
            }
        }

        // =========================================================================
        // 3. REGLA DE ORO: INTEGRACIÓN DE MOVIMIENTO CON ESCALADO Y * 0.55
        // =========================================================================
        private void IntegratePlayerMotion(Player p, float dirX, float dirY, bool sprint, float staminaDrainFactor = 1.0f)
        {
            float length = (float)Math.Sqrt(dirX * dirX + (dirY * ASPECT_RATIO_Y_DIST) * (dirY * ASPECT_RATIO_Y_DIST));
            if (length > 0.001f)
            {
                dirX /= length;
                dirY /= length;

                p.DirX = dirX;
                p.DirY = dirY;

                // El desgaste afecta tambien a la IA: un equipo que presiona
                // sin descanso acaba corriendo mas lento y defends peor.
                float effectiveSpeed = p.BaseSpeed * p.GetFatigueFactor();
                if (sprint && p.Stamina > 10f)
                {
                    effectiveSpeed *= p.SprintMultiplier;
                    p.Stamina -= 0.65f * staminaDrainFactor;
                    if (p.Stamina < 0f) p.Stamina = 0f;
                }
                else
                {
                    if (p.Stamina < Player.MaxStamina)
                    {
                        p.Stamina += 0.40f;
                        if (p.Stamina > Player.MaxStamina) p.Stamina = Player.MaxStamina;
                    }
                }

                // Aplicación estricta de Y * 0.55
                p.X += dirX * effectiveSpeed;
                p.Y += dirY * (effectiveSpeed * ASPECT_RATIO_Y_SPEED);
                p.ClampToBounds();
            }
            else
            {
                if (p.Stamina < Player.MaxStamina)
                {
                    p.Stamina += 0.50f;
                    if (p.Stamina > Player.MaxStamina) p.Stamina = Player.MaxStamina;
                }
            }
        }

        // =========================================================================
        // PORTEROS: RUSH OUT + ANTICIPACIÓN BALÍSTICA SOBRE LÍNEA DE GOL
        // =========================================================================
        private void UpdateGoalkeepers(Player[] blueTeam, Player[] redTeam, Ball ball, bool bluePossession, bool redPossession)
        {
            UpdateSingleGoalkeeper(blueTeam[0], blueTeam, redTeam, ball, true, redPossession);
            UpdateSingleGoalkeeper(redTeam[0], redTeam, blueTeam, ball, false, bluePossession);
        }

        private void UpdateSingleGoalkeeper(Player gk, Player[] teammates, Player[] opponents, Ball ball, bool isBlueGk, bool oppHasBall)
        {
            float goalLineX = isBlueGk ? 12.0f : 108.0f;
            float targetX = goalLineX;
            float targetY = 20.0f;

            // 1. Proyección balística con fricción dinámica no lineal hacia la línea de gol
            float intersectY = 20.0f;
            int framesToLine = 0;
            float arrivalSpeed = 0f;
            bool hasShotIntersection = ball.PredictGoalLineIntersection(goalLineX, out intersectY, out framesToLine, out arrivalSpeed);

            // 2. Detección de "Rush Out": balón entra al área y hay delantero solo
            bool ballInBox = isBlueGk ? (ball.X <= 32.0f && ball.X >= 10.0f && ball.Y >= 8.0f && ball.Y <= 32.0f)
                                      : (ball.X >= 88.0f && ball.X <= 110.0f && ball.Y >= 8.0f && ball.Y <= 32.0f);

            bool ballEnteringBox = isBlueGk ? (ball.Vx < -0.30f && ball.X <= 42.0f && ball.X >= 10.0f)
                                            : (ball.Vx > 0.30f && ball.X >= 78.0f && ball.X <= 110.0f);

            // Identificar delantero rival más peligroso (portador o más cercano)
            Player dangerousStriker = null;
            float closestOppDist = float.MaxValue;
            for (int i = 0; i < opponents.Length; i++)
            {
                Player opp = opponents[i];
                if (opp.Role == PlayerRole.Goalkeeper) continue;
                if (opp.HasBall)
                {
                    dangerousStriker = opp;
                    break;
                }
                float dist = Vector2D.DistVisual(opp.X, opp.Y, ball.X, ball.Y);
                if (dist < closestOppDist)
                {
                    closestOppDist = dist;
                    dangerousStriker = opp;
                }
            }

            // Evaluar si el delantero está "solo" (sin defensas cubriendo la línea hacia meta)
            bool isStrikerAlone = false;
            if (dangerousStriker != null && (ballInBox || ballEnteringBox))
            {
                bool hasCoveringDefender = false;
                for (int t = 1; t < teammates.Length; t++)
                {
                    Player def = teammates[t];
                    if (def == gk) continue;

                    if (isBlueGk)
                    {
                        if (def.X < dangerousStriker.X + 1.5f && Math.Abs(def.Y - dangerousStriker.Y) < 5.0f)
                        {
                            hasCoveringDefender = true;
                            break;
                        }
                    }
                    else
                    {
                        if (def.X > dangerousStriker.X - 1.5f && Math.Abs(def.Y - dangerousStriker.Y) < 5.0f)
                        {
                            hasCoveringDefender = true;
                            break;
                        }
                    }
                }

                if (!hasCoveringDefender)
                {
                    isStrikerAlone = true;
                }
            }

            float distGkBallVisual = Vector2D.DistVisual(gk.X, gk.Y, ball.X, ball.Y);
            bool shouldRushOut = false;

            // El portero decide salir si el balón está entrando o en el área, el delantero está solo y no hay tiro directo inminente
            if ((ballInBox || ballEnteringBox) && isStrikerAlone && distGkBallVisual < 16.0f && !hasShotIntersection)
            {
                int rushProbability = (Difficulty == GameDifficulty.Leyenda) ? 85 : ((Difficulty == GameDifficulty.Dificil) ? 70 : ((Difficulty == GameDifficulty.Normal) ? 50 : 25));
                if (rand.Next(100) < rushProbability)
                {
                    shouldRushOut = true;
                }
            }

            int cooldown = isBlueGk ? gkSaveCooldownBlue : gkSaveCooldownRed;

            if (shouldRushOut)
            {
                // RUSH OUT: Salida agresiva al achique para cerrar el ángulo de tiro
                targetX = isBlueGk ? Math.Min(24.0f, ball.X - 0.5f) : Math.Max(96.0f, ball.X + 0.5f);
                targetY = ball.Y;

                // Desplazamiento rápido de achique
                gk.X += (targetX - gk.X) * 0.35f;
                gk.Y += (targetY - gk.Y) * (0.60f * ASPECT_RATIO_Y_SPEED);
                gk.DirX = isBlueGk ? 1f : -1f;
                gk.DirY = 0f;

                // Si el portero llega a los pies del delantero o al balón dentro del área
                if (distGkBallVisual <= 2.5f && cooldown <= 0)
                {
                    if (dangerousStriker != null) dangerousStriker.HasBall = false;
                    ball.IsControlled = false;

                    float clearDirX = isBlueGk ? 1.0f : -1.0f;
                    ball.Kick(clearDirX, (rand.Next(2) == 0 ? 0.35f : -0.35f), 2.10f);
                    ball.LastKicker = gk;

                    SaveMessage = isBlueGk ? "¡TER STEGEN SE LANZA A LOS PIES Y SALVA EL MANO A MANO!"
                                           : "¡KEYLOR NAVAS SALE RÁPIDO Y DESBARATA EL MANO A MANO!";
                    SaveMessageTimer = 35;

                    if (isBlueGk) gkSaveCooldownBlue = 30;
                    else gkSaveCooldownRed = 30;
                }
            }
            else
            {
                // ANTICIPACIÓN BALÍSTICA SOBRE LA LÍNEA DE GOL
                if (hasShotIntersection && framesToLine <= 45)
                {
                    // Desplazamiento lateral directo al punto de corte predicho con fricción
                    targetY = Math.Max(17.2f, Math.Min(22.8f, intersectY));
                    targetX = goalLineX;
                }
                else
                {
                    // Posicionamiento sobre la bisectriz del balón frente al arco
                    targetY = 20.0f + (ball.Y - 20.0f) * 0.40f;
                    targetY = Math.Max(17.5f, Math.Min(22.5f, targetY));
                    targetX = goalLineX;
                }

                // Integración de velocidad del portero sobre la línea con compresión Y * 0.55
                gk.Y += (targetY - gk.Y) * (0.58f * ASPECT_RATIO_Y_SPEED);
                gk.X += (targetX - gk.X) * 0.25f;
                gk.DirX = isBlueGk ? 1f : -1f;
                gk.DirY = 0f;

                bool inCatchZone = isBlueGk ? (ball.X <= 28f && ball.X >= 10f && ball.Vx < -0.30f)
                                            : (ball.X >= 92f && ball.X <= 110f && ball.Vx > 0.30f);

                if (!ball.IsControlled && inCatchZone && ball.Y >= 16.5f && ball.Y <= 23.5f && cooldown <= 0)
                {
                    float distVisualToBall = Vector2D.DistVisual(gk.X, gk.Y, ball.X, ball.Y);
                    if (distVisualToBall <= 3.5f)
                    {
                        EvaluateGoalkeeperSave(gk, ball, isBlueGk, intersectY, arrivalSpeed, framesToLine);
                    }
                }
            }
        }

        private void EvaluateGoalkeeperSave(Player gk, Ball ball, bool isBlueGk, float intersectY, float arrivalSpeed, int framesToLine)
        {
            float distVisual = Vector2D.DistVisual(gk.X, gk.Y, ball.X, ball.Y);
            float distToLineTarget = Math.Abs(gk.Y - intersectY) * ASPECT_RATIO_Y_DIST;
            float effectiveSpeed = (arrivalSpeed > 0.05f) ? arrivalSpeed : ball.GetSpeed();

            // Probabilidad base alta para porteros de élite
            float saveChance = 0.88f;

            // 1. Penalización si el portero no ha alcanzado la altura del impacto en la línea
            saveChance -= distToLineTarget * 0.15f;
            saveChance -= distVisual * 0.08f;

            // 2. Influencia fundamental de la velocidad residual tras la fricción progresiva:
            // Tiros largos: arrivalSpeed se amortigua por debajo de 1.4 -> alta probabilidad de parada limpia (Catch).
            // Tiros a quemarropa: arrivalSpeed supera 2.0 -> penalización severa por falta de tiempo de reacción.
            if (effectiveSpeed > 1.70f)
            {
                saveChance -= (effectiveSpeed - 1.70f) * 0.42f;
            }
            else
            {
                saveChance += (1.70f - effectiveSpeed) * 0.18f;
            }

            // 3. Tiros ajustados a los postes (17.2 o 22.8)
            float distFromCenter = Math.Abs(intersectY - 20.0f);
            if (distFromCenter > 2.0f)
            {
                saveChance -= (distFromCenter - 2.0f) * 0.12f;
            }

            // 4. Modulador por perfil de dificultad
            if (!isBlueGk)
            {
                if (Difficulty == GameDifficulty.Leyenda) saveChance += 0.12f;
                else if (Difficulty == GameDifficulty.Dificil) saveChance += 0.05f;
                else if (Difficulty == GameDifficulty.Facil) saveChance -= 0.18f;
            }

            // Clamping de probabilidad
            if (saveChance < 0.15f) saveChance = 0.15f;
            if (saveChance > 0.96f) saveChance = 0.96f;

            if (rand.NextDouble() < saveChance)
            {
                // En tiros largos amortiguados (arrivalSpeed < 1.45) y bien posicionados,
                // el portero EMBOLSA EL BALÓN limpiamente (Catch save)
                if (effectiveSpeed < 1.45f && distVisual < 2.5f)
                {
                    ball.X = gk.X + (isBlueGk ? 1.5f : -1.5f);
                    ball.Y = gk.Y;
                    ball.Vx = 0f;
                    ball.Vy = 0f;

                    float clearDirX = isBlueGk ? 1.0f : -1.0f;
                    ball.Kick(clearDirX, (rand.Next(2) == 0 ? 0.25f : -0.25f), 2.2f);
                    ball.LastKicker = gk;

                    SaveMessage = isBlueGk ? "¡TER STEGEN SE HACE CON EL BALÓN SIN DAR REBOTE!"
                                           : "¡KEYLOR NAVAS ATRAPA EL DISPARO LEJANO!";
                    SaveMessageTimer = 35;
                }
                else
                {
                    // En tiros potentes o ajustados, DESVÍA A CÓRNER / REBOTE DEFENSIVO (Parry save)
                    ball.Vx = -ball.Vx * 0.45f;
                    ball.Vy = (ball.Y < 20f ? -0.80f : 0.80f);

                    SaveMessage = isBlueGk ? "¡PALMADA SALVADORA DE TER STEGEN A CÓRNER!"
                                           : "¡VOLADA ESPECTACULAR DE KEYLOR NAVAS!";
                    SaveMessageTimer = 35;
                }

                if (isBlueGk) gkSaveCooldownBlue = 25;
                else gkSaveCooldownRed = 25;
            }
        }

        // =========================================================================
        // MÉTODOS AUXILIARES: BÚFER TEMPORAL, DIFICULTAD DINÁMICA Y PASES
        // =========================================================================
        private void RecordBallSample(Ball ball)
        {
            ballHistory[ballHistoryIndex] = new Vector2D(ball.X, ball.Y);
            ballHistoryIndex = (ballHistoryIndex + 1) % BallHistoryCapacity;
            if (ballHistoryCount < BallHistoryCapacity) ballHistoryCount++;
        }

        private Vector2D GetPerceivedBallPosition(int delayFrames, float noise)
        {
            if (ballHistoryCount <= 0) return new Vector2D(60f, 20f);

            int actualDelay = Math.Min(delayFrames, ballHistoryCount - 1);
            int sampleIdx = (ballHistoryIndex - 1 - actualDelay + BallHistoryCapacity) % BallHistoryCapacity;
            Vector2D sample = ballHistory[sampleIdx];

            if (noise > 0.001f)
            {
                float nx = (float)(rand.NextDouble() * 2.0 - 1.0) * noise;
                float ny = (float)(rand.NextDouble() * 2.0 - 1.0) * (noise * ASPECT_RATIO_Y_SPEED);
                return new Vector2D(sample.X + nx, sample.Y + ny);
            }

            return sample;
        }

        private Vector2D GetAnticipatedBallPosition(Ball ball, int anticipationFrames)
        {
            if (anticipationFrames <= 0)
            {
                return new Vector2D(ball.X, ball.Y);
            }

            Vector2D fut = ball.PredictBallPosition(anticipationFrames);

            if (fut.X < 8f) fut.X = 8f;
            if (fut.X > 112f) fut.X = 112f;
            if (fut.Y < 5f) fut.Y = 5f;
            if (fut.Y > 35f) fut.Y = 35f;

            return fut;
        }

        private void UpdateDynamicDifficulty(int homeScore, int awayScore)
        {
            if (!EnableDynamicDifficulty)
            {
                CurrentProfile = BaseProfile;
                return;
            }

            int diff = homeScore - awayScore;
            if (diff >= 2 && Difficulty != GameDifficulty.Leyenda)
            {
                DifficultyProfile higher = DifficultyProfile.GetProfile((GameDifficulty)Math.Min(3, (int)Difficulty + 1));
                CurrentProfile = DifficultyProfile.Lerp(BaseProfile, higher, 0.65f);
            }
            else if (diff <= -2 && Difficulty != GameDifficulty.Facil)
            {
                DifficultyProfile lower = DifficultyProfile.GetProfile((GameDifficulty)Math.Max(0, (int)Difficulty - 1));
                CurrentProfile = DifficultyProfile.Lerp(BaseProfile, lower, 0.65f);
            }
            else
            {
                CurrentProfile = BaseProfile;
            }
        }

        private Player GetBallCarrier(Player[] blueTeam, Player[] redTeam, Ball ball)
        {
            if (!ball.IsControlled) return null;

            for (int i = 0; i < blueTeam.Length; i++)
            {
                if (blueTeam[i].HasBall) return blueTeam[i];
            }
            for (int i = 0; i < redTeam.Length; i++)
            {
                if (redTeam[i].HasBall) return redTeam[i];
            }
            return null;
        }

        /// <summary>
        /// Asigna la posesión del balón a un único jugador, dejando al resto
        /// sin la bandera HasBall. Mantiene el invariante "un solo dueño".
        /// </summary>
        private static void SetExclusiveBallOwner(Player[] blueTeam, Player[] redTeam, Player owner)
        {
            for (int i = 0; i < blueTeam.Length; i++)
                if (blueTeam[i] != owner) blueTeam[i].HasBall = false;
            for (int i = 0; i < redTeam.Length; i++)
                if (redTeam[i] != owner) redTeam[i].HasBall = false;
            if (owner != null) owner.HasBall = true;
        }

        private Player FindOpenRedTeammate(Player[] redTeam, Player passer, Player[] blueTeam, float decisionNoise)
        {
            Player bestTeammate = null;
            Player secondBestTeammate = null;
            float bestSafety = -1f;
            float secondSafety = -1f;

            for (int i = 1; i < redTeam.Length; i++)
            {
                Player t = redTeam[i];
                if (t == passer) continue;

                float minOppDist = float.MaxValue;
                for (int b = 0; b < blueTeam.Length; b++)
                {
                    float d = Vector2D.DistVisual(blueTeam[b].X, blueTeam[b].Y, t.X, t.Y);
                    if (d < minOppDist) minOppDist = d;
                }

                float forwardScore = (passer.X - t.X) * 0.22f;
                float score = minOppDist + forwardScore;

                if (score > bestSafety)
                {
                    secondSafety = bestSafety;
                    secondBestTeammate = bestTeammate;

                    bestSafety = score;
                    bestTeammate = t;
                }
                else if (score > secondSafety)
                {
                    secondSafety = score;
                    secondBestTeammate = t;
                }
            }

            if (secondBestTeammate != null && rand.NextDouble() < decisionNoise)
            {
                return secondBestTeammate;
            }

            return bestTeammate;
        }
    }
}
