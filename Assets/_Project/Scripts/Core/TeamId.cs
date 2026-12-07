namespace GrandBazaar
{
    /// <summary>İki takım. Her takımın kendi nesne türü vardır (ör. saatler, çantalar).</summary>
    public enum TeamId
    {
        A = 0,
        B = 1
    }

    public static class TeamIdExtensions
    {
        public static TeamId Other(this TeamId team) => team == TeamId.A ? TeamId.B : TeamId.A;
    }
}
