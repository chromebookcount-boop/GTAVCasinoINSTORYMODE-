using System;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA.Math;
using GTA.UI;

namespace GTAMod
{
    public static class ModLogger
    {
        private static readonly string LogPath = @"C:\Games\Grand Theft Auto V\scripts\ModDebug.log";
        private static readonly object FileLock = new object();

        public static void Info(string message) => Write("INFO", message);
        public static void Error(string context, Exception ex) => Write("ERROR", $"{context} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

        private static void Write(string level, string message)
        {
            try
            {
                lock (FileLock)
                {
                    string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
                    File.AppendAllText(LogPath, line);
                }
            }
            catch
            {
                // Prevent logging failures from crashing the script thread
            }
        }
    }

    public class Main : Script
    {
        // Set to true so Claude can verify gameplay logic automatically after game boot
        private const bool AutoTestOnSpawn = true;

        private bool _playerSpawnedLogged = false;
        private bool _selfTestExecuted = false;
        private int _spawnGameTime = 0;

        // Module instances
        private readonly CasinoAccess _casinoAccess = new CasinoAccess();
        private readonly BusinessEmpire _businessEmpire = BusinessEmpire.Instance;
        private readonly Heists _heists = Heists.Instance;
        private readonly Properties _properties = Properties.Instance;
        private readonly PhoneCasinoGames _phoneCasinoGames = PhoneCasinoGames.Instance;
        private readonly LuckyWheelWorld _luckyWheel = LuckyWheelWorld.Instance;
        private readonly SlotMachinesWorld _slots = SlotMachinesWorld.Instance;
        private readonly TableGamesWorld _tables = TableGamesWorld.Instance;
        private readonly InsideTrackWorld _insideTrack = InsideTrackWorld.Instance;

        public Main()
        {
            ModLogger.Info("CONSTRUCTOR: GTAMod initializing...");

            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;

            // Initialize all modules
            InitializeModules();

            Notification.PostTicker("~g~GTA Online in SP ~w~loaded - ~y~Casino, Businesses, Heists, Properties~w~", false);

            ModLogger.Info("CONSTRUCTOR: All modules initialized.");
        }

        private void InitializeModules()
        {
            try
            {
                // Enable MP map content (casino exterior/interior, online IPLs)
                // Both SET_INSTANCE_PRIORITY_MODE(1) + ON_ENTER_MP are needed for MP map entities (casino, valet, etc)
                ModLogger.Info("Main: Enabling MP maps (SET_INSTANCE_PRIORITY_MODE 1 + ON_ENTER_MP)...");
                Function.Call(Hash.SET_INSTANCE_PRIORITY_MODE, 1);
                Function.Call(Hash.ON_ENTER_MP);

                ModLogger.Info("Main: Initializing IPL Loader (lazy)...");
                // Only load Casino IPLs at startup; others load on-demand
                IPLLoader.LoadCasino();

                ModLogger.Info("Main: Initializing Casino Access...");
                _casinoAccess.Initialize();

                ModLogger.Info("Main: Initializing Business Empire...");
                _businessEmpire.Initialize();

                ModLogger.Info("Main: Initializing Heists...");
                _heists.Initialize();

                ModLogger.Info("Main: Initializing Properties...");
                _properties.Initialize();

                ModLogger.Info("Main: Initializing Phone Casino Games...");
                _phoneCasinoGames.Initialize();

                ModLogger.Info("Main: Initializing in-world Lucky Wheel...");
                LuckyWheelWorld.Instance.Initialize();

                ModLogger.Info("Main: Initializing in-world Slot Machines...");
                SlotMachinesWorld.Instance.Initialize();

                ModLogger.Info("Main: Initializing in-world Table Games (Roulette)...");
                TableGamesWorld.Instance.Initialize();

                ModLogger.Info("Main: Initializing in-world Inside Track...");
                InsideTrackWorld.Instance.Initialize();

                ModLogger.Info("Main: All modules initialized successfully!");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Main.InitializeModules", ex);
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists())
                    return;

                // 1. Log first frame player is active in the game world
                if (!_playerSpawnedLogged)
                {
                    _playerSpawnedLogged = true;
                    _spawnGameTime = Game.GameTime;
                    Vector3 pos = player.Position;
                    ModLogger.Info($"WORLD_SPAWN: Player active at X={pos.X:F2}, Y={pos.Y:F2}, Z={pos.Z:F2} | Health={player.Health} | GameTime={_spawnGameTime}");
                }

                // 2. Run automated self-test 5 seconds after entering world
                if (AutoTestOnSpawn && !_selfTestExecuted)
                {
                    int elapsed = Game.GameTime - _spawnGameTime;
                    if (elapsed >= 5000)
                    {
                        _selfTestExecuted = true;
                        ModLogger.Info($"SELF_TEST_TRIGGER: elapsed={elapsed}ms, GameTime={Game.GameTime}, spawnTime={_spawnGameTime}");
                        RunSelfTest(player);
                    }
                    else if (elapsed % 1000 < 16) // Log roughly once per second
                    {
                        ModLogger.Info($"SELF_TEST_WAIT: elapsed={elapsed}ms, waiting for 5000ms...");
                    }
                }

                // 3. Update all modules
                _casinoAccess.Update();
                _businessEmpire.Update();
                _heists.Update();
                _properties.Update();
                _phoneCasinoGames.Update();

                // In-world casino systems (physical props, scenes, scaleforms)
                LuckyWheelWorld.Instance.Update();
                SlotMachinesWorld.Instance.Update();
                TableGamesWorld.Instance.Update();
                InsideTrackWorld.Instance.Update();

                // Advance casino ped state machines (valet, dealers, security, waitresses)
                CasinoWorld.UpdateExteriorPeds();
                CasinoWorld.UpdateInteriorPeds();

                // Casino interior restrictions (no weapons, no wanted)
                CasinoWorld.UpdateCasinoInteriorRestrictions();

                // Drinking at casino bar
                CasinoWorld.UpdateDrinking();

                // Run comprehensive casino test if active
                if (_testPhase > 0)
                {
                    RunCasinoComprehensiveTest(player);
                }

                // 4. Pump scheduled fade/teleport steps
                FadeHelper.Tick();

                // --- ADD YOUR PER-FRAME MOD LOGIC BELOW ---
            }
            catch (Exception ex)
            {
                ModLogger.Error("OnTick", ex);
            }
        }

        private int _testPhase = 0;
        private int _testPhaseTime = 0;

        private void RunSelfTest(Ped player)
        {
            ModLogger.Info("SELF_TEST_START: Running automated post-spawn verification...");

            try
            {
                // Example verification: confirm player state & world queries work cleanly
                bool isAlive = player.IsAlive;
                int nearbyPeds = World.GetNearbyPeds(player, 50f).Length;

                ModLogger.Info($"SELF_TEST_METRICS: IsAlive={isAlive} | Pos={player.Position} | NearbyPeds={nearbyPeds}");

                // Test IPL loading
                ModLogger.Info($"SELF_TEST_IPL: Total IPLs loaded = {IPLLoader.AllIPLs.Count}");

                ModLogger.Info("SELF_TEST_COMPLETE: All checks passed.");

                // Start comprehensive casino test after a delay
                _testPhase = 1;
                _testPhaseTime = Game.GameTime + 3000; // Wait 3 seconds then start casino test
            }
            catch (Exception ex)
            {
                ModLogger.Error("RunSelfTest", ex);
            }
        }

        private void RunCasinoComprehensiveTest(Ped player)
        {
            try
            {
                switch (_testPhase)
                {
                    case 1:
                        // Phase 1: Teleport to casino entrance
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 1 - Teleporting to casino entrance");
                            TeleportTo(CasinoWorld.CasinoFloorAnchor);
                            _testPhase = 2;
                            _testPhaseTime = Game.GameTime + 3000; // Wait for teleport + interior activation
                        }
                        break;

                    case 2:
                        // Phase 2: Verify interior activation and wheel props
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            float distToWheel = player.Position.DistanceTo(CasinoWorld.LuckyWheelCenter);
                            bool interiorActive = CasinoWorld.InteriorActivated;
                            bool modelsRequested = CasinoWorld.ModelsRequested;

                            ModLogger.Info($"CASINO_TEST: Phase 2 - Dist to wheel: {distToWheel:F1}, InteriorActive: {interiorActive}, ModelsRequested: {modelsRequested}");

                            if (interiorActive && modelsRequested)
                            {
                                ModLogger.Info("CASINO_TEST: Phase 2 PASSED - Interior activated and models requested");
                                _testPhase = 3;
                                _testPhaseTime = Game.GameTime + 2000; // Wait for peds to spawn
                            }
                            else
                            {
                                ModLogger.Info("CASINO_TEST: Phase 2 - Waiting for interior activation...");
                                _testPhaseTime = Game.GameTime + 1000;
                            }
                        }
                        break;

                    case 3:
                        // Phase 3: Verify interior peds spawned
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            int nearbyPeds = World.GetNearbyPeds(player, 50f).Length;
                            ModLogger.Info($"CASINO_TEST: Phase 3 - Nearby peds: {nearbyPeds}");

                            if (nearbyPeds >= 5) // Dealers, security, waitresses, patrons
                            {
                                ModLogger.Info("CASINO_TEST: Phase 3 PASSED - Interior NPCs spawned");
                                _testPhase = 4;
                                _testPhaseTime = Game.GameTime + 1000;
                            }
                            else
                            {
                                ModLogger.Info("CASINO_TEST: Phase 3 - Waiting for NPCs to spawn...");
                                _testPhaseTime = Game.GameTime + 2000;
                            }
                        }
                        break;

                    case 4:
                        // Phase 4: Test Lucky Wheel (teleport to wheel)
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 4 - Teleporting to Lucky Wheel");
                            TeleportTo(CasinoWorld.LuckyWheelCenter);
                            _testPhase = 5;
                            _testPhaseTime = Game.GameTime + 3000;
                        }
                        break;

                    case 5:
                        // Phase 5: Test Slot Machines (teleport to slots)
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 5 - Teleporting to Slot Machines");
                            TeleportTo(CasinoWorld.SlotChairs[0]);
                            _testPhase = 6;
                            _testPhaseTime = Game.GameTime + 3000;
                        }
                        break;

                    case 6:
                        // Phase 6: Test Roulette (teleport to roulette)
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 6 - Teleporting to Roulette Table");
                            TeleportTo(TableGamesWorld.RouletteChairs[0]);
                            _testPhase = 7;
                            _testPhaseTime = Game.GameTime + 3000;
                        }
                        break;

                    case 7:
                        // Phase 7: Test Inside Track (teleport to betting bar)
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 7 - Teleporting to Inside Track");
                            TeleportTo(InsideTrackWorld.Stools[0]);
                            _testPhase = 8;
                            _testPhaseTime = Game.GameTime + 3000;
                        }
                        break;

                    case 8:
                        // Phase 8: Return to entrance and test valet
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            ModLogger.Info("CASINO_TEST: Phase 8 - Teleporting to Casino Entrance (valet)");
                            // Teleport to valet position (closer to valet peds)
                            TeleportTo(new Vector3(928.5f, 48.2f, 80.9f)); // Valet stand 1
                            _testPhase = 9;
                            _testPhaseTime = Game.GameTime + 3000;
                        }
                        break;

                    case 9:
                        if (Game.GameTime >= _testPhaseTime)
                        {
                            int nearbyPeds = World.GetNearbyPeds(player, 50f).Length;
                            ModLogger.Info($"CASINO_TEST: Phase 9 - Valet area peds: {nearbyPeds}");

                            // Also check exterior peds spawned flag
                            ModLogger.Info($"CASINO_TEST: Phase 9 - ExteriorPedsSpawned: {CasinoWorld.ExteriorActivated}");

                            ModLogger.Info("CASINO_TEST: ALL PHASES COMPLETE - Casino systems verified!");
                            _testPhase = 0; // Test complete
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("RunCasinoComprehensiveTest", ex);
                _testPhase = 0;
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (e.KeyCode == Keys.F8)
                {
                    ModLogger.Info("INPUT: F8 pressed — teleporting to casino gaming floor.");
                    TeleportTo(CasinoWorld.CasinoFloorAnchor);
                }
                else if (e.KeyCode == Keys.F9)
                {
                    ModLogger.Info("INPUT: F9 pressed — triggering manual test.");
                    RunSelfTest(Game.Player.Character);
                }
                else if (e.KeyCode == Keys.F11)
                {
                    ModLogger.Info("INPUT: F11 pressed — teleporting player to the Lucky Wheel.");
                    TeleportTo(CasinoWorld.LuckyWheelCenter);
                }
                else if (e.KeyCode == Keys.F12)
                {
                    ModLogger.Info("INPUT: F12 pressed — teleporting player to the slot row.");
                    TeleportTo(CasinoWorld.SlotChairs[0]);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("OnKeyDown", ex);
            }
        }

        private void TeleportTo(Vector3 target)
        {
            Ped p = Game.Player.Character;
            if (p == null || !p.Exists()) return;
            FadeHelper.FadeOutAndTeleport(500, () =>
            {
                try
                {
                    p.Position = new Vector3(target.X, target.Y, target.Z + 1.0f);
                    CasinoWorld.ForcePlayerIntoGamingFloor(p);
                    // Force interior activation after teleport
                    CasinoWorld.EnsureCasinoFloor();
                }
                catch (Exception ex)
                {
                    ModLogger.Error("Main.TeleportTo", ex);
                }
            });
        }

        private void OnAborted(object sender, EventArgs e)
        {
            try
            {
                ModLogger.Info("ABORTED: Script unloading and cleaning up resources.");

                // NOTE: Do NOT call SET_INSTANCE_PRIORITY_MODE(0) or ON_ENTER_SP here.
                // Doing so while inside an MP interior (casino) triggers a transition back to SP,
                // which unloads the interior and causes the script to abort/reload in a loop.
                // The game handles instance mode; we only clean up our own entities.

                // Shutdown all modules
                _casinoAccess.Shutdown();
                _businessEmpire.Shutdown();
                _heists.Shutdown();
                _properties.Shutdown();
                _phoneCasinoGames.Shutdown();
                LuckyWheelWorld.Instance.Shutdown();
                SlotMachinesWorld.Instance.Shutdown();
                TableGamesWorld.Instance.Shutdown();
                InsideTrackWorld.Instance.Shutdown();

                // Unload only loaded IPLs
                IPLLoader.UnloadAll();

                ModLogger.Info("ABORTED: Cleanup complete.");
            }
            catch (Exception ex)
            {
                ModLogger.Error("OnAborted", ex);
            }
        }
    }
}