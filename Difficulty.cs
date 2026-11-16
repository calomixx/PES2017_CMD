using System;

namespace PES2017_CMD
{
    public enum GameDifficulty
    {
        Facil = 0,
        Normal = 1,
        Dificil = 2,
        Leyenda = 3
    }

    public struct DifficultyProfile
    {
        public int reactionDelayFrames;
        public float perceptionNoise;
        public float decisionNoise;
        public float pressAggression;
        public float coverQuality;
        public float passLaneAwareness;
        public float interceptionRadius;
        public int anticipationFrames;
        public int teamworkUpdateFrames;
        public float staminaDrainFactor;

        public static DifficultyProfile GetProfile(GameDifficulty difficulty, float aiQuality = 1.0f)
        {
            DifficultyProfile p = new DifficultyProfile();

            switch (difficulty)
            {
                case GameDifficulty.Facil:
                    p.reactionDelayFrames = 10;
                    p.perceptionNoise = 2.0f;
                    p.decisionNoise = 0.35f;
                    p.pressAggression = 0.30f;
                    p.coverQuality = 0.20f;
                    p.passLaneAwareness = 0.20f;
                    p.interceptionRadius = 1.0f;
                    p.anticipationFrames = 0;
                    p.teamworkUpdateFrames = 15;
                    p.staminaDrainFactor = 1.2f;
                    break;

                case GameDifficulty.Normal:
                    p.reactionDelayFrames = 5;
                    p.perceptionNoise = 1.0f;
                    p.decisionNoise = 0.15f;
                    p.pressAggression = 0.50f;
                    p.coverQuality = 0.50f;
                    p.passLaneAwareness = 0.50f;
                    p.interceptionRadius = 1.5f;
                    p.anticipationFrames = 3;
                    p.teamworkUpdateFrames = 8;
                    p.staminaDrainFactor = 1.0f;
                    break;

                case GameDifficulty.Dificil:
                    p.reactionDelayFrames = 2;
                    p.perceptionNoise = 0.4f;
                    p.decisionNoise = 0.05f;
                    p.pressAggression = 0.75f;
                    p.coverQuality = 0.80f;
                    p.passLaneAwareness = 0.80f;
                    p.interceptionRadius = 2.0f;
                    p.anticipationFrames = 6;
                    p.teamworkUpdateFrames = 4;
                    p.staminaDrainFactor = 1.0f;
                    break;

                case GameDifficulty.Leyenda:
                default:
                    p.reactionDelayFrames = 0;
                    p.perceptionNoise = 0.0f;
                    p.decisionNoise = 0.0f;
                    p.pressAggression = 0.90f;
                    p.coverQuality = 1.00f;
                    p.passLaneAwareness = 1.00f;
                    p.interceptionRadius = 2.5f;
                    p.anticipationFrames = 10;
                    p.teamworkUpdateFrames = 2;
                    p.staminaDrainFactor = 1.0f;
                    break;
            }

            // Dificultad por equipo: modulación por calidad táctica de la plantilla
            if (aiQuality > 0.01f && Math.Abs(aiQuality - 1.0f) > 0.001f)
            {
                p.pressAggression = Math.Min(1.0f, p.pressAggression * aiQuality);
                p.coverQuality = Math.Min(1.0f, p.coverQuality * aiQuality);
                p.passLaneAwareness = Math.Min(1.0f, p.passLaneAwareness * aiQuality);
                p.interceptionRadius = Math.Max(0.8f, p.interceptionRadius * aiQuality);

                if (aiQuality < 1.0f)
                {
                    p.perceptionNoise *= (2.0f - aiQuality);
                    p.decisionNoise *= (2.0f - aiQuality);
                }
            }

            return p;
        }

        public static DifficultyProfile Lerp(DifficultyProfile a, DifficultyProfile b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;

            DifficultyProfile r = new DifficultyProfile();
            r.reactionDelayFrames = (int)Math.Round(a.reactionDelayFrames + (b.reactionDelayFrames - a.reactionDelayFrames) * t);
            r.perceptionNoise = a.perceptionNoise + (b.perceptionNoise - a.perceptionNoise) * t;
            r.decisionNoise = a.decisionNoise + (b.decisionNoise - a.decisionNoise) * t;
            r.pressAggression = a.pressAggression + (b.pressAggression - a.pressAggression) * t;
            r.coverQuality = a.coverQuality + (b.coverQuality - a.coverQuality) * t;
            r.passLaneAwareness = a.passLaneAwareness + (b.passLaneAwareness - a.passLaneAwareness) * t;
            r.interceptionRadius = a.interceptionRadius + (b.interceptionRadius - a.interceptionRadius) * t;
            r.anticipationFrames = (int)Math.Round(a.anticipationFrames + (b.anticipationFrames - a.anticipationFrames) * t);
            r.teamworkUpdateFrames = Math.Max(1, (int)Math.Round(a.teamworkUpdateFrames + (b.teamworkUpdateFrames - a.teamworkUpdateFrames) * t));
            r.staminaDrainFactor = a.staminaDrainFactor + (b.staminaDrainFactor - a.staminaDrainFactor) * t;
            return r;
        }
    }
}
