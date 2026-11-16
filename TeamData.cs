using System;

namespace PES2017_CMD
{
    public class TeamData
    {
        public string Name { get; set; }
        public string ShortName { get; set; }
        public ConsoleColor PrimaryColor { get; set; }
        public ConsoleColor SecondaryColor { get; set; }

        public int SpeedRating { get; set; }
        public int ShotRating { get; set; }
        public int DefenseRating { get; set; }

        public float SpeedMultiplier { get; set; }
        public float ShotMultiplier { get; set; }
        public float DefenseMultiplier { get; set; }
        public float AiQuality { get; set; }

        public string StarPlayer { get; set; }
        public string Stadium { get; set; }

        public string[] PlayerNames { get; set; }
        public int[] PlayerNumbers { get; set; }
        public PlayerRole[] PlayerRoles { get; set; }

        public TeamData(string name, string shortName, ConsoleColor primary, ConsoleColor secondary,
                        int speed, int shot, int defense, string star, string stadium,
                        string[] names, int[] numbers, PlayerRole[] roles, float aiQuality = 1.0f)
        {
            Name = name;
            ShortName = shortName;
            PrimaryColor = primary;
            SecondaryColor = secondary;
            SpeedRating = speed;
            ShotRating = shot;
            DefenseRating = defense;

            SpeedMultiplier = speed / 88.0f;
            ShotMultiplier = shot / 88.0f;
            DefenseMultiplier = defense / 88.0f;
            AiQuality = aiQuality;

            StarPlayer = star;
            Stadium = stadium;
            PlayerNames = names;
            PlayerNumbers = numbers;
            PlayerRoles = roles;
        }

        public static TeamData[] GetAvailableTeams()
        {
            return new TeamData[]
            {
                // 1. FC Barcelona
                new TeamData(
                    "FC BARCELONA", "BAR", ConsoleColor.Blue, ConsoleColor.Cyan,
                    88, 92, 85, "L. Messi (#10)", "CAMP NOU",
                    new string[] { "M. TER STEGEN", "G. PIQUÉ", "J. MASCHERANO", "NEYMAR JR", "L. MESSI" },
                    new int[] { 1, 3, 14, 11, 10 },
                    new PlayerRole[] { PlayerRole.Goalkeeper, PlayerRole.Defender, PlayerRole.Defender, PlayerRole.Forward, PlayerRole.Forward },
                    1.02f
                ),

                // 2. Real Madrid
                new TeamData(
                    "REAL MADRID", "RMA", ConsoleColor.White, ConsoleColor.Red,
                    92, 94, 88, "C. Ronaldo (#7)", "SANTIAGO BERNABÉU",
                    new string[] { "K. NAVAS", "S. RAMOS", "PEPE", "G. BALE", "C. RONALDO" },
                    new int[] { 1, 4, 3, 11, 7 },
                    new PlayerRole[] { PlayerRole.Goalkeeper, PlayerRole.Defender, PlayerRole.Defender, PlayerRole.Forward, PlayerRole.Forward },
                    1.04f
                ),

                // 3. Argentina
                new TeamData(
                    "ARGENTINA", "ARG", ConsoleColor.Cyan, ConsoleColor.White,
                    87, 91, 86, "L. Messi (#10)", "MONUMENTAL",
                    new string[] { "E. MARTÍNEZ", "N. OTAMENDI", "C. ROMERO", "Á. DI MARÍA", "L. MESSI" },
                    new int[] { 23, 19, 13, 11, 10 },
                    new PlayerRole[] { PlayerRole.Goalkeeper, PlayerRole.Defender, PlayerRole.Defender, PlayerRole.Forward, PlayerRole.Forward },
                    0.98f
                ),

                // 4. Venezuela
                new TeamData(
                    "VENEZUELA", "VEN", ConsoleColor.DarkRed, ConsoleColor.Yellow,
                    85, 83, 86, "S. Rondón (#23)", "MONUMENTAL DE MATURÍN",
                    new string[] { "W. FARIÑEZ", "Y. OSORIO", "J. CHANCELLOR", "Y. SOTELDO", "S. RONDÓN" },
                    new int[] { 1, 3, 4, 10, 23 },
                    new PlayerRole[] { PlayerRole.Goalkeeper, PlayerRole.Defender, PlayerRole.Defender, PlayerRole.Forward, PlayerRole.Forward },
                    0.88f
                )
            };
        }
    }
}
