namespace GrandBazaar
{
    /// <summary>
    /// Puan tablosu. Karar: rakibi vurmak +5, yanlış kişiyi (NPC) vurmak -2, görevler +7 ile +10 arası. Para bulmak puan vermez (satıcılarda harcanır).
    /// Beraberlikte: önce doğru vuruş sayısı, sonra bulunan para kesesi sayısı.
    /// </summary>
    public sealed class ScoreBoard
    {
        public const int HitPoints = 5;
        public const int WrongHitPoints = -2;
        /// <summary>Her takım her bölgeye bu kadar para saklar.</summary>
        public const int StashesPerZone = 2;
        public const int StashesPerTeam = StashesPerZone * 3;

        readonly int[] points = new int[2];
        readonly int[] itemsFound = new int[2];
        readonly int[] correctHits = new int[2];

        public int Points(TeamId team) => points[(int)team];
        public int ItemsFound(TeamId team) => itemsFound[(int)team];
        public int CorrectHits(TeamId team) => correctHits[(int)team];

        /// <summary>Takım rakibin sakladığı bir parayı buldu (puan yok, sadece beraberlik bozar).</summary>
        public void AddItemFound(TeamId team) => itemsFound[(int)team]++;

        public void AddCorrectHit(TeamId team)
        {
            correctHits[(int)team]++;
            points[(int)team] += HitPoints;
        }

        /// <summary>Takımdan biri görevini tamamladı.</summary>
        public void AddMission(TeamId team, int value) => points[(int)team] += value;

        public void AddWrongHit(TeamId team) => points[(int)team] += WrongHitPoints;

        /// <summary>Kazanan takım; tam beraberlikte null.</summary>
        public TeamId? Winner()
        {
            int c = Compare(points);
            if (c == 0) c = Compare(correctHits);
            if (c == 0) c = Compare(itemsFound);
            if (c > 0) return TeamId.A;
            if (c < 0) return TeamId.B;
            return null;
        }

        public void Reset()
        {
            for (int i = 0; i < 2; i++)
            {
                points[i] = 0;
                itemsFound[i] = 0;
                correctHits[i] = 0;
            }
        }

        static int Compare(int[] values) => values[0].CompareTo(values[1]);
    }
}
