using System;
using GTA;

namespace GTAMod
{
    /// <summary>
    /// Casino chip wallet + session statistics. Pure state — all casino play happens in the world
    /// (physical props, synchroized scenes, scaleforms), never in a phone app or text menu.
    /// </summary>
    public sealed class PhoneCasinoGames
    {
        private static readonly Lazy<PhoneCasinoGames> _instance = new Lazy<PhoneCasinoGames>(() => new PhoneCasinoGames());
        public static PhoneCasinoGames Instance => _instance.Value;

        // Virtual chip wallet: the stub DLL lacks GET/SET_PED_INNER_MONEY, so Game.Player.Money
        // natives are unusable; chips are tracked in-world and banked via MULTIPLAYER_WALLET natives.
        public int CasinoCredit { get; set; } = 1000;

        public long TotalBet { get; private set; }
        public long TotalWon { get; private set; }
        public int GamesPlayed { get; private set; }
        public int BiggestWin { get; private set; }

        public void RecordBet(int amount) { TotalBet += amount; GamesPlayed++; }
        public void RecordWin(int amount)
        {
            TotalWon += amount;
            if (amount > BiggestWin) BiggestWin = amount;
        }

        public void Initialize()
        {
            ModLogger.Info("PhoneCasinoGames: chip wallet ready (no menu UI — in-world systems drive play)");
        }

        public void Update() { }

        public void Shutdown()
        {
            ModLogger.Info($"PhoneCasinoGames: session — Bet: ${TotalBet}, Won: ${TotalWon}, Games: {GamesPlayed}, Biggest Win: ${BiggestWin}");
        }
    }
}
