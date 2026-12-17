using System;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// In-world Diamond Casino Lucky Wheel at its exact GTA Online interior coordinates.
    /// Physical wheel prop (vw_prop_vw_luckywheel_02a), native synchroized-scene seating with the
    /// real ANIM_CASINO_A@AMB@CASINO@GAMES@LUCKY7WHEEL@* animations, dlc_vw_casino_lucky_wheel_sounds
    /// sound bank, and instructional_buttons scaleform UI. No CASINO_LUCKY_WHEEL scaleform (doesn't exist).
    /// Based on decompiled casino_lucky_wheel.c (func_162, func_57, func_973).
    /// </summary>
    public sealed class LuckyWheelWorld
    {
        private static readonly Lazy<LuckyWheelWorld> _instance = new Lazy<LuckyWheelWorld>(() => new LuckyWheelWorld());
        public static LuckyWheelWorld Instance => _instance.Value;

        // Verified data from _research\casino_lucky_wheel.c
        private const string WheelDictMale = "ANIM_CASINO_A@AMB@CASINO@GAMES@LUCKY7WHEEL@MALE";
        private const string WheelDictFemale = "ANIM_CASINO_A@AMB@CASINO@GAMES@LUCKY7WHEEL@FEMALE";
        private const string WheelSoundBank = "dlc_vw_casino_lucky_wheel_sounds";

        private const float PromptRange = 14.0f;
        private const float SpinDuration = 6000;

        private string _dict;
        private int _wheelProp;
        private int _scene;
        private int _dealer;
        private int _spinSound = -1, _tickSound = -1, _winSound = -1;
        private int _instrScaleform;

        private enum State { Idle, Entering, Ready, Spinning, Result }
        private State _state = State.Idle;
        private int _stateTime;
        private int _nextTick;
        private int _winningSector = -1;
        private int _effortLevel = 0;
        private int _spinAnimIndex = 0;

        // 12 wheel sectors (chips awards), from the Lucky Wheel prize layout
        private static readonly string[] SectorNames =
        {
            "5,000 Chips", "10,000 Chips", "20,000 Chips", "50,000 Chips", "100,000 Chips", "250,000 Chips",
            "Clothing", "Weapon", "RP Boost", "Vehicle Discount", "Mystery Prize", "Double Chips"
        };
        private static readonly int[] SectorChips = { 5000, 10000, 20000, 50000, 100000, 250000, 0, 0, 0, 0, 0, 0 };

        // Wheel spin animations (func_162 in casino_lucky_wheel.c) - 20 variants per effort level (0=low, 1=med, 2=high)
        private static readonly string[][] SpinAnimsByEffort = new[]
        {
            // Low effort (0-19)
            new[]
            {
                "spinningwheel_low_effort_01_wheel", "spinningwheel_low_effort_02_wheel", "spinningwheel_low_effort_03_wheel",
                "spinningwheel_low_effort_04_wheel", "spinningwheel_low_effort_05_wheel", "spinningwheel_low_effort_06_wheel",
                "spinningwheel_low_effort_07_wheel", "spinningwheel_low_effort_08_wheel", "spinningwheel_low_effort_09_wheel",
                "spinningwheel_low_effort_10_wheel", "spinningwheel_low_effort_11_wheel", "spinningwheel_low_effort_12_wheel",
                "spinningwheel_low_effort_13_wheel", "spinningwheel_low_effort_14_wheel", "spinningwheel_low_effort_15_wheel",
                "spinningwheel_low_effort_16_wheel", "spinningwheel_low_effort_17_wheel", "spinningwheel_low_effort_18_wheel",
                "spinningwheel_low_effort_19_wheel", "spinningwheel_low_effort_20_wheel"
            },
            // Medium effort (0-19)
            new[]
            {
                "spinningwheel_med_effort_01_wheel", "spinningwheel_med_effort_02_wheel", "spinningwheel_med_effort_03_wheel",
                "spinningwheel_med_effort_04_wheel", "spinningwheel_med_effort_05_wheel", "spinningwheel_med_effort_06_wheel",
                "spinningwheel_med_effort_07_wheel", "spinningwheel_med_effort_08_wheel", "spinningwheel_med_effort_09_wheel",
                "spinningwheel_med_effort_10_wheel", "spinningwheel_med_effort_11_wheel", "spinningwheel_med_effort_12_wheel",
                "spinningwheel_med_effort_13_wheel", "spinningwheel_med_effort_14_wheel", "spinningwheel_med_effort_15_wheel",
                "spinningwheel_med_effort_16_wheel", "spinningwheel_med_effort_17_wheel", "spinningwheel_med_effort_18_wheel",
                "spinningwheel_med_effort_19_wheel", "spinningwheel_med_effort_20_wheel"
            },
            // High effort (0-19)
            new[]
            {
                "spinningwheel_high_effort_01_wheel", "spinningwheel_high_effort_02_wheel", "spinningwheel_high_effort_03_wheel",
                "spinningwheel_high_effort_04_wheel", "spinningwheel_high_effort_05_wheel", "spinningwheel_high_effort_06_wheel",
                "spinningwheel_high_effort_07_wheel", "spinningwheel_high_effort_08_wheel", "spinningwheel_high_effort_09_wheel",
                "spinningwheel_high_effort_10_wheel", "spinningwheel_high_effort_11_wheel", "spinningwheel_high_effort_12_wheel",
                "spinningwheel_high_effort_13_wheel", "spinningwheel_high_effort_14_wheel", "spinningwheel_high_effort_15_wheel",
                "spinningwheel_high_effort_16_wheel", "spinningwheel_high_effort_17_wheel", "spinningwheel_high_effort_18_wheel",
                "spinningwheel_high_effort_19_wheel", "spinningwheel_high_effort_20_wheel"
            }
        };

        // Idle anim names for the wheel (from anim dict)
        private const string WheelIdleAnim = "ArmRaisedIDLE_wheel";
        private const string WheelSpinToIdleAnim = "SpinStart_ArmRaisedIDLE_to_BaseIDLE";

        private int _wheelBaseProp = 0;
        private bool _propsCreated = false;

        private readonly Random _rng = new Random();

        public void Initialize()
        {
            _dict = WheelDictMale;
            CasinoWorld.RequestAnimDict(_dict);
            int wheelModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_02a");
            int baseModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_01a");
            CasinoWorld.RequestModel(wheelModel);
            CasinoWorld.RequestModel(baseModel);
            CasinoWorld.Log("LuckyWheel: wheel disc + base models + anim dict requested");
            _instrScaleform = CasinoWorld.RequestScaleform("instructional_buttons");
        }

        /// <summary>
        /// Create wheel props (base + disc) when casino interior activates.
        /// Call this from CasinoWorld.EnsureCasinoFloor() after interior entity sets are activated.
        /// </summary>
        public void CreateWheelPropsIfNeeded()
        {
            if (_propsCreated) return;
            if (!CasinoWorld.InteriorActivated) return;

            try
            {
                // Ensure wheel base (stand with lights/frame) exists at func_57() position
                int baseModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_01a");
                if (CasinoWorld.ModelLoaded(baseModel))
                {
                    _wheelBaseProp = CasinoWorld.CreateProp(baseModel, CasinoWorld.LuckyWheelStandPos, true);
                    CasinoWorld.ModelNoLongerNeeded(baseModel);
                    CasinoWorld.Log("LuckyWheel: wheel base created at " + CasinoWorld.LuckyWheelStandPos);
                }
                else
                {
                    CasinoWorld.RequestModel(baseModel);
                    return; // wait for model to stream
                }

                // Ensure wheel disc (rotating prize wheel with prize wedges) exists at center
                int wheelModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_02a");
                if (CasinoWorld.ModelLoaded(wheelModel))
                {
                    _wheelProp = CasinoWorld.CreateProp(wheelModel, CasinoWorld.LuckyWheelCenter, true);
                    CasinoWorld.ModelNoLongerNeeded(wheelModel);
                    CasinoWorld.Log("LuckyWheel: wheel disc created at " + CasinoWorld.LuckyWheelCenter);
                }
                else
                {
                    CasinoWorld.RequestModel(wheelModel);
                    return; // wait for model to stream
                }

                // Play idle anim on wheel disc so prize wedges are visible
                if (_wheelProp != 0)
                {
                    CasinoWorld.PlayEntityAnim(_wheelProp, _dict, WheelIdleAnim, 10000f);
                }

                _propsCreated = true;
            }
            catch (Exception ex) { ModLogger.Error("LuckyWheel.CreateWheelPropsIfNeeded", ex); }
        }

        public void Update()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            // Ensure casino floor is activated first
            CasinoWorld.EnsureCasinoFloor();

            // Check if interior is ready (only once interior is activated)
            if (!_interiorReady) return;

            // Then check distance - player must be near the wheel
            float dist = player.Position.DistanceTo(CasinoWorld.LuckyWheelCenter);
            if (dist > 100f) return; // Player not in casino, skip all logic

            switch (_state)
            {
                case State.Idle:
                    if (dist < PromptRange)
                    {
                        CasinoWorld.ShowHelp("Press ~INPUT_CONTEXT~ to spin the ~y~Lucky Wheel~w~.");
                        if (dist < 5f && CasinoWorld.ContextJustPressed())
                            EnterWheel(player);
                    }
                    break;

                case State.Entering:
                    if (CasinoWorld.ScenePhase(_scene) >= 0.99f || Game.GameTime - _stateTime > 4000)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "ArmRaisedIDLE", 16.0f, -4.0f, 5, 0, 1000f, 0);
                        CasinoWorld.SetFacialOverride("ArmRaisedIDLE", _dict);
                        _state = State.Ready;
                        _stateTime = Game.GameTime;
                        CasinoWorld.SoundFrontend("DLC_VW_CONTINUE", "dlc_vw_table_games_frontend_sounds");
                    }
                    break;

                case State.Ready:
                    CasinoWorld.ShowHelp("Press ~INPUT_FRONTEND_ACCEPT~ to ~y~SPIN~w~. Press ~INPUT_FRONTEND_CANCEL~ to leave.");
                    if (CasinoWorld.FrontendAcceptJustPressed())
                        Spin(player);
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendCancel))
                        ExitWheel(player);
                    break;

                case State.Spinning:
                    if (Game.GameTime >= _nextTick && Game.GameTime - _stateTime < SpinDuration - 500)
                    {
                        _tickSound = CasinoWorld.NewSoundId();
                        CasinoWorld.PlaySoundFromCoord(_tickSound, "Spin_Single_Ticks", CasinoWorld.LuckyWheelCenter, WheelSoundBank);
                        _nextTick = Game.GameTime + 300;
                    }
                    if (Game.GameTime - _stateTime >= SpinDuration)
                    {
                        FinishSpin(player);
                    }
                    break;

                case State.Result:
                    DrawPrizeScaleform();
                    if (Game.GameTime - _stateTime > 4500)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "ArmRaisedIDLE", 16.0f, -4.0f, 5, 0, 1000f, 0);
                        _state = State.Ready;
                        _stateTime = Game.GameTime;
                    }
                    break;
            }
        }

        private bool _interiorReady => CasinoWorld.InteriorActivated && CasinoWorld.ModelsRequested;

        private void EnterWheel(Ped player)
        {
            try
            {
                // Ensure player is in the gaming floor room
                CasinoWorld.ForcePlayerIntoGamingFloor(player);

                // Stand the player at the wheel face, facing it, then join the real scene
                // Scene origin at func_57() position from casino_lucky_wheel.c
                Vector3 stand = CasinoWorld.LuckyWheelStandPos;
                Function.Call(Hash.SET_ENTITY_COORDS, player, stand.X, stand.Y, stand.Z, false, false, false, false);
                Function.Call(Hash.SET_ENTITY_HEADING, player, 90f);

                // Scene rotation from func_999/func_1001 logic - 90 degrees Z
                _scene = CasinoWorld.CreateScene(stand, new Vector3(0f, 0f, 90f), 2, false, false, 1f, 0f, 1f);

                // Add player to scene with enter animation
                CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "Enter_to_ArmRaisedIDLE", 4f, -4f, 5, 0, 1000f, 0);

                // Add WHEEL BASE to synchronized scene (frame/lights at stand position)
                int baseModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_01a");
                EnsureWheelProp();
                if (_wheelBaseProp != 0)
                {
                    CasinoWorld.AddMapEntityToScene(_scene, baseModel, CasinoWorld.LuckyWheelStandPos, _dict,
                        "vw_prop_vw_luckywheel_01a_BASE", 2f, -1.5f, 13);
                }

                // Add WHEEL DISC to synchronized scene (rotating prize wheel at center)
                int wheelModel = CasinoWorld.Joaat("vw_prop_vw_luckywheel_02a");
                if (_wheelProp != 0)
                {
                    CasinoWorld.AddMapEntityToScene(_scene, wheelModel, CasinoWorld.LuckyWheelCenter, _dict,
                        "vw_prop_vw_luckywheel_02a_WHEEL", 2f, -1.5f, 13);
                    CasinoWorld.PlayEntityAnim(_wheelProp, _dict, WheelIdleAnim, 10000f);
                }

                // Add DEALER to synchronized scene (from func_973 in casino_lucky_wheel.c)
                if (_dealer == 0)
                {
                    int dealerModel = CasinoWorld.Joaat("s_m_y_casino_01");
                    if (CasinoWorld.ModelValid(dealerModel))
                    {
                        CasinoWorld.RequestModel(dealerModel);
                        // Dealer position from decompiled scripts
                        Vector3 dealerPos = new Vector3(1111.052f, 229.8579f, -50.6409f);
                        _dealer = CasinoWorld.CreatePedAt(dealerModel, dealerPos, 180f);
                        if (_dealer != 0)
                        {
                            CasinoWorld.AddPedToScene(_dealer, _scene, _dict, "ArmRaisedIDLE", 16.0f, -4.0f, 5, 0, 1000f, 0);
                            CasinoWorld.Log("LuckyWheel: dealer added to synchronized scene");
                        }
                    }
                }

                CasinoWorld.StartScene(_scene);

                _state = State.Entering;
                _stateTime = Game.GameTime;
                CasinoWorld.Log("LuckyWheel: player joined synchronized scene at wheel");
            }
            catch (Exception ex) { ModLogger.Error("LuckyWheel.EnterWheel", ex); _state = State.Idle; }
        }

        private void EnsureWheelProp()
        {
            // Props should already be created by CreateWheelPropsIfNeeded().
            // This is a fallback in case they weren't created yet.
            if (!_propsCreated)
            {
                CreateWheelPropsIfNeeded();
            }
        }

        private void Spin(Ped player)
        {
            // Pick winning sector (0-11) - this determines the effort level and anim index per func_162
            // func_162 logic: effort level is determined by sector, anim index by sector within that effort
            _winningSector = _rng.Next(12);

            // func_162 mapping from casino_lucky_wheel.c:
            // Sectors 0-3 (low value) -> low effort (0), anim index = sector
            // Sectors 4-7 (mid value) -> medium effort (1), anim index = sector - 4
            // Sectors 8-11 (high value) -> high effort (2), anim index = sector - 8
            if (_winningSector <= 3)
            {
                _effortLevel = 0;
                _spinAnimIndex = _winningSector;
            }
            else if (_winningSector <= 7)
            {
                _effortLevel = 1;
                _spinAnimIndex = _winningSector - 4;
            }
            else
            {
                _effortLevel = 2;
                _spinAnimIndex = _winningSector - 8;
            }

            string spinAnim = SpinAnimsByEffort[_effortLevel][_spinAnimIndex];

            // Reset wheel rotation and play spin anim on wheel prop (synced via scene map entity)
            Function.Call(Hash.SET_ENTITY_ROTATION, _wheelProp, 0f, 0f, 0f, 2, true);
            CasinoWorld.PlayEntityAnim(_wheelProp, _dict, spinAnim, 1000f);

            // Player anim for spinning (effort-specific)
            string playerSpinAnim;
            switch (_effortLevel)
            {
                case 0: playerSpinAnim = "ArmRaisedIDLE_to_SpinningIDLE_Low"; break;
                case 1: playerSpinAnim = "ArmRaisedIDLE_to_SpinningIDLE_Med"; break;
                default: playerSpinAnim = "ArmRaisedIDLE_to_SpinningIDLE_High"; break;
            }
            CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, playerSpinAnim, 4f, -4f, 5, 0, 1000f, 0);

            _spinSound = CasinoWorld.NewSoundId();
            CasinoWorld.PlaySoundFromCoord(_spinSound, "Spin_Start", CasinoWorld.LuckyWheelCenter, WheelSoundBank);

            _state = State.Spinning;
            _stateTime = Game.GameTime;
            _nextTick = Game.GameTime + 400;
            CasinoWorld.SoundFrontend("DLC_VW_RULES", "dlc_vw_table_games_frontend_sounds");
            CasinoWorld.Log($"LuckyWheel: spin started, sector {_winningSector} ({SectorNames[_winningSector]}), effort {_effortLevel}, anim {_spinAnimIndex}");
        }

        private void FinishSpin(Ped player)
        {
            int chips = SectorChips[_winningSector];
            if (chips > 0)
            {
                CasinoWorld.AwardChips(chips);
                _winSound = CasinoWorld.NewSoundId();
                CasinoWorld.PlaySoundFromCoord(_winSound, "Win", CasinoWorld.LuckyWheelCenter, WheelSoundBank);
                CasinoWorld.SetSoundVar(_winSound, "winSize", chips);
            }

            // Wheel returns to idle
            if (_wheelProp != 0)
            {
                CasinoWorld.PlayEntityAnim(_wheelProp, _dict, WheelSpinToIdleAnim, 1000f);
            }

            CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "SpinStart_ArmRaisedIDLE_to_BaseIDLE", 4f, -4f, 5, 0, 1000f, 0);
            _state = State.Result;
            _stateTime = Game.GameTime;
            CasinoWorld.Log($"LuckyWheel: spin complete -> {SectorNames[_winningSector]}");
            GTA.UI.Screen.ShowSubtitle($"~y~LUCKY WHEEL~w~ ~g~{SectorNames[_winningSector]}~w~", 4000);
        }

        private void ExitWheel(Ped player)
        {
            CasinoWorld.StopScene(_scene);
            CasinoWorld.ResetFacial();
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, player);
            CasinoWorld.ReleaseSound(_spinSound);
            CasinoWorld.ReleaseSound(_tickSound);
            CasinoWorld.ReleaseSound(_winSound);
            _spinSound = _tickSound = _winSound = -1;
            _scene = 0;
            _dealer = 0; // Dealer will be cleaned up by Shutdown
            _state = State.Idle;
            CasinoWorld.Log("LuckyWheel: player left the wheel");
        }

        private void DrawPrizeScaleform()
        {
            if (!CasinoWorld.ScaleformLoaded(_instrScaleform)) return;

            CasinoWorld.BeginMethod(_instrScaleform, "CLEAR_ALL");
            CasinoWorld.EndMethod();
            CasinoWorld.BeginMethod(_instrScaleform, "SET_MAX_WIDTH");
            CasinoWorld.AddFloat(1f);
            CasinoWorld.EndMethod();

            CasinoWorld.BeginMethod(_instrScaleform, "SET_DATA_SLOT");
            CasinoWorld.AddInt(0);
            CasinoWorld.PushScaleformString("~y~" + SectorNames[_winningSector]);
            CasinoWorld.AddBool(true);
            CasinoWorld.EndMethod();

            CasinoWorld.BeginMethod(_instrScaleform, "SET_BACKGROUND_COLOUR");
            CasinoWorld.AddInt(0); CasinoWorld.AddInt(0); CasinoWorld.AddInt(0); CasinoWorld.AddInt(80);
            CasinoWorld.EndMethod();

            CasinoWorld.BeginMethod(_instrScaleform, "DRAW_INSTRUCTIONAL_BUTTONS");
            CasinoWorld.AddInt(0);
            CasinoWorld.EndMethod();

            CasinoWorld.DrawScaleformFullscreen(_instrScaleform);
        }

        public void Shutdown()
        {
            try { if (_scene != 0) CasinoWorld.StopScene(_scene); } catch { }
            try { CasinoWorld.ResetFacial(); } catch { }
            try { CasinoWorld.DeleteEntity(_wheelProp); } catch { }
            try { CasinoWorld.DeleteEntity(_wheelBaseProp); } catch { }
            try { CasinoWorld.DeleteEntity(_dealer); } catch { }
            try { CasinoWorld.ReleaseSound(_spinSound); } catch { }
            try { CasinoWorld.ReleaseSound(_tickSound); } catch { }
            try { CasinoWorld.ReleaseSound(_winSound); } catch { }
            try { CasinoWorld.RemoveAnimDict(_dict); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_instrScaleform); } catch { }
            _wheelProp = 0; _wheelBaseProp = 0; _scene = 0; _dealer = 0;
            _propsCreated = false;
            _state = State.Idle;
        }
    }
}