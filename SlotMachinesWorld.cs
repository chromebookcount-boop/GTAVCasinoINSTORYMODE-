using System;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// In-world Diamond Casino slot machines at their exact interior coordinates.
    /// Physical props (vw_prop_casino_slot_0Na), real sit/spin synchroized scenes
    /// (anim_casino_a@amb@casino@games@slots@male), the authentic SLOT_MACHINE scaleform
    /// with Named Render Target, and the dlc_vw_casino_slot_machine_* sound banks. No phone menus.
    /// Based on decompiled casino_slots.c (func_239, func_255, func_256).
    /// </summary>
    public sealed class SlotMachinesWorld
    {
        private static readonly Lazy<SlotMachinesWorld> _instance = new Lazy<SlotMachinesWorld>(() => new SlotMachinesWorld());
        public static SlotMachinesWorld Instance => _instance.Value;

        private const string SlotsDict = "anim_casino_a@amb@casino@games@slots@male";
        private const string SlotsSoundBank = "dlc_vw_casino_slot_machine_ak_player_sounds";
        private const float PromptRange = 10f;

        // Theme mapping from decompiled casino_slots.c func_255: {6, 2, 3, 7, 4, 5, 1, 8}
        // Model pattern: "vw_prop_casino_slot_0" + theme + "a"
        private static readonly int[] ThemeMap = { 6, 2, 3, 7, 4, 5, 1, 8 };

        private int _scene;
        private int _machineProp;
        private int _activeMachine; // index of machine the player is at
        private int _betIndex = 1;   // bet tier index
        private static readonly int[] BetTiers = { 10, 50, 100, 500, 1000 };

        private int _spinSound = -1, _winSound = -1;
        private int _slotScaleform;
        private int _namedRendertargetId = 0;
        private enum State { Idle, Sitting, Playing, Spinning, Result }
        private State _state = State.Idle;
        private int _stateTime;

        private int[] _reels = new int[3];
        private int _payout;

        private readonly Random _rng = new Random();

        public void Initialize()
        {
            CasinoWorld.RequestAnimDict(SlotsDict);

            // Setup Named Render Target for SLOT_MACHINE scaleform (required by the game)
            // From casino_slots.c func_239: REGISTER_NAMED_RENDERTARGET("slot_machine"), LINK_NAMED_RENDERTARGET(modelHash)
            _slotScaleform = CasinoWorld.RequestScaleform("SLOT_MACHINE");

            CasinoWorld.Log("SlotMachines: anim dict + SLOT_MACHINE scaleform requested");
        }

        public void Update()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                float distToCasino = player.Position.DistanceTo(CasinoWorld.LuckyWheelCenter);
                if (distToCasino > 100f) return; // Player not in casino, skip all logic

                CasinoWorld.EnsureCasinoFloor();

                int near = FindNearestChair(player);
                float chairDist = near >= 0 ? player.Position.DistanceTo(CasinoWorld.SlotChairs[near]) : 999f;

                switch (_state)
                {
                    case State.Idle:
                        if (near >= 0 && chairDist < PromptRange)
                        {
                            CasinoWorld.ShowHelp("Press ~INPUT_CONTEXT~ to play the ~y~Slot Machine~w~.");
                            if (chairDist < 2.5f && CasinoWorld.ContextJustPressed())
                                Sit(near, player);
                        }
                        break;

                    case State.Sitting:
                        if (CasinoWorld.ScenePhase(_scene) >= 0.99f || Game.GameTime - _stateTime > 4000)
                        {
                            CasinoWorld.AddPedToScene(player.Handle, _scene, SlotsDict, "base_idle", 16.0f, -4.0f, 5, 0, 1000f, 0);
                            _state = State.Playing;
                            _stateTime = Game.GameTime;
                            CasinoWorld.SoundFrontend("welcome_stinger", SlotsSoundBank);
                        }
                        break;

                    case State.Playing:
                        DrawSlotScaleform(); // Draw scaleform every frame
                        CasinoWorld.ShowHelp("~INPUT_CONTEXT~ ~y~SPIN~w~ (~INPUT_FRONTEND_UP~/~INPUT_FRONTEND_DOWN~ bet) - ~INPUT_FRONTEND_CANCEL~ leave");
                        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendUp))
                        {
                            if (_betIndex < BetTiers.Length - 1) { _betIndex++; SetBetScaleform(); }
                        }
                        else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendDown))
                        {
                            if (_betIndex > 0) { _betIndex--; SetBetScaleform(); }
                        }
                        else if (CasinoWorld.ContextJustPressed())
                        {
                            Spin(player);
                        }
                        else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendCancel))
                        {
                            StandUp(player);
                        }
                        break;

                    case State.Spinning:
                        DrawSlotScaleform(); // Draw scaleform every frame (shows spinning reels)
                        if (Game.GameTime - _stateTime >= 2600)
                            ResolveSpin(player);
                        break;

                    case State.Result:
                        DrawSlotScaleform(); // Draw scaleform every frame (shows result)
                        if (Game.GameTime - _stateTime > 3500)
                        {
                            CasinoWorld.AddPedToScene(player.Handle, _scene, SlotsDict, "base_idle", 16.0f, -4.0f, 5, 0, 1000f, 0);
                            _state = State.Playing;
                            _stateTime = Game.GameTime;
                        }
                        break;
                }

                if (_state != State.Idle) CasinoWorld.SetTableGamesCamera(518572876);
            }
            catch (Exception ex)
            {
                ModLogger.Error("SlotMachinesWorld.Update", ex);
                _state = State.Idle; // safety reset
            }
        }

        private int FindNearestChair(Ped player)
        {
            int best = -1;
            float bestDist = 999f;
            for (int i = 0; i < CasinoWorld.SlotChairs.Length; i++)
            {
                float d = player.Position.DistanceTo(CasinoWorld.SlotChairs[i]);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        private void Sit(int machine, Ped player)
        {
            try
            {
                _activeMachine = machine;
                Vector3 chair = CasinoWorld.SlotChairs[machine];
                Vector3 machinePos = CasinoWorld.SlotMachines[machine];

                int modelHash = ModelForMachine(machine);
                if (!CasinoWorld.ModelLoaded(modelHash))
                {
                    CasinoWorld.RequestModel(modelHash);
                    return; // model not streamed yet; retry next press
                }

                // Delete existing machine prop if switching machines
                if (_machineProp != 0)
                {
                    CasinoWorld.DeleteEntity(_machineProp);
                    _machineProp = 0;
                }

                // Create machine prop (scene will add map entity)
                _machineProp = CasinoWorld.CreateProp(modelHash, machinePos, true);

                // Register named render target for this machine model
                // From casino_slots.c: REGISTER_NAMED_RENDERTARGET("slot_machine"), LINK_NAMED_RENDERTARGET(modelHash)
                SetupNamedRenderTarget(modelHash);

                // Initialize scaleform with theme ONCE when sitting down
                if (CasinoWorld.ScaleformLoaded(_slotScaleform))
                {
                    SetThemeScaleform();
                    SetBetScaleform();
                }

                // Real scene: chair anchor, player joins, machine added as scene map entity
                _scene = CasinoWorld.CreateScene(chair, new Vector3(0f, 0f, 90f), 2, false, false, 1f, 0f, 1f);
                CasinoWorld.AddPedToScene(player.Handle, _scene, SlotsDict, "enter_left", 4f, -8f, 13, 16, 1000f, 0);
                CasinoWorld.AddMapEntityToScene(_scene, modelHash, machinePos, SlotsDict,
                    SlotModelName(machine) + "_SLOTMACHINE", 2f, -1.5f, 13);
                CasinoWorld.StartScene(_scene);

                CasinoWorld.SetTableGamesCamera(518572876);
                _state = State.Sitting;
                _stateTime = Game.GameTime;
                CasinoWorld.Log($"SlotMachines: player seated at machine {SlotModelName(machine)} (theme {ThemeMap[machine % ThemeMap.Length]})");
            }
            catch (Exception ex) { ModLogger.Error("SlotMachines.Sit", ex); _state = State.Idle; }
        }

        private void SetupNamedRenderTarget(int modelHash)
        {
            try
            {
                // Release any existing named render target first (in case of machine switch)
                Function.Call(Hash.RELEASE_NAMED_RENDERTARGET, "slot_machine");
                _namedRendertargetId = 0;

                // Register the named render target "slot_machine"
                Function.Call(Hash.REGISTER_NAMED_RENDERTARGET, "slot_machine", false);
                // Link it to the slot machine model
                Function.Call(Hash.LINK_NAMED_RENDERTARGET, modelHash);
                // Get the render target ID for drawing
                _namedRendertargetId = Function.Call<int>(Hash.GET_NAMED_RENDERTARGET_RENDER_ID, "slot_machine");
                CasinoWorld.Log($"SlotMachines: Named render target set up for model {modelHash}");
            }
            catch (Exception ex) { ModLogger.Error("SlotMachines.SetupNamedRenderTarget", ex); }
        }

        private static string SlotModelName(int machine)
        {
            int theme = ThemeMap[machine % ThemeMap.Length];
            return "vw_prop_casino_slot_0" + theme + "a";
        }

        private static int ModelForMachine(int machine) => CasinoWorld.Joaat(SlotModelName(machine));

        private void Spin(Ped player)
        {
            int bet = BetTiers[_betIndex];
            if (CasinoWorld.Chips < bet)
            {
                GTA.UI.Screen.ShowSubtitle("~r~Not enough chips!~w~", 2000);
                return;
            }
            CasinoWorld.DeductChips(bet);

            for (int i = 0; i < 3; i++) _reels[i] = _rng.Next(0, 8);

            _spinSound = CasinoWorld.NewSoundId();
            CasinoWorld.PlaySoundFromPed(_spinSound, "start_spin", player, SlotsSoundBank);
            CasinoWorld.AddPedToScene(player.Handle, _scene, SlotsDict, "press_spin", 4f, -4f, 5, 0, 1000f, 0);

            SetBetScaleform();
            SetSpinScaleform(_reels); // Trigger scaleform reel spin animation
            _state = State.Spinning;
            _stateTime = Game.GameTime;
        }

        private void SetSpinScaleform(int[] reels)
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;
            CasinoWorld.BeginMethod(_slotScaleform, "SET_REELS");
            CasinoWorld.AddInt(reels[0]);
            CasinoWorld.AddInt(reels[1]);
            CasinoWorld.AddInt(reels[2]);
            CasinoWorld.EndMethod();
            CasinoWorld.Log($"SlotMachines: SET_REELS({reels[0]}, {reels[1]}, {reels[2]}) called on scaleform");
        }

        private void ResolveSpin(Ped player)
        {
            int bet = BetTiers[_betIndex];
            _payout = Payout(_reels, bet);

            string sample = _payout >= bet * 20 ? "jackpot" : (_payout > bet ? "big_win" : (_payout > 0 ? "small_win" : "no_win"));
            _winSound = CasinoWorld.NewSoundId();
            CasinoWorld.PlaySoundFromPed(_winSound, sample, player, SlotsSoundBank);

            if (_payout > 0) CasinoWorld.AwardChips(_payout);

            CasinoWorld.AddPedToScene(player.Handle, _scene, SlotsDict, "win", 4f, -4f, 5, 0, 1000f, 0);
            SetLastWinScaleform(_payout);
            SetMessageScaleform(ReelLine(_reels) + "  " + (_payout > 0 ? "+$ " + _payout : "no win"));

            _state = State.Result;
            _stateTime = Game.GameTime;
            CasinoWorld.Log($"SlotMachines: reels [{_reels[0]},{_reels[1]},{_reels[2]}] bet {bet} payout {_payout}");
        }

        private void StandUp(Ped player)
        {
            CasinoWorld.StopScene(_scene);
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, player);
            _scene = 0;
            _state = State.Idle;
            CasinoWorld.ReleaseSound(_spinSound);
            CasinoWorld.ReleaseSound(_winSound);
            _spinSound = _winSound = -1;

            // Release named render target
            try { Function.Call(Hash.RELEASE_NAMED_RENDERTARGET, "slot_machine"); } catch { }
            _namedRendertargetId = 0;

            CasinoWorld.Log("SlotMachines: player left the machine");
        }

        // Payout table matching the classic 8-symbol slot layout
        private int Payout(int[] reels, int bet)
        {
            if (reels[0] == reels[1] && reels[1] == reels[2])
            {
                int[] mult = { 3, 5, 8, 10, 15, 20, 50, 100 };
                return bet * mult[reels[0]];
            }
            int cherries = 0;
            for (int i = 0; i < 3; i++) if (reels[i] == 0) cherries++;
            if (cherries >= 2) return bet * 2;
            if (cherries == 1) return bet;
            return 0;
        }

        private static string ReelLine(int[] reels)
        {
            string[] symbols = { "🍒", "🍋", "🍊", "🍇", "🔔", "BAR", "7", "💎" };
            return symbols[reels[0]] + " | " + symbols[reels[1]] + " | " + symbols[reels[2]];
        }

        // ==================== SLOT_MACHINE scaleform methods (SET_THEME / SET_BET / SET_LAST_WIN / SET_MESSAGE) ====================
        private void SetThemeScaleform()
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;
            int theme = ThemeMap[_activeMachine % ThemeMap.Length];
            CasinoWorld.BeginMethod(_slotScaleform, "SET_THEME");
            CasinoWorld.AddInt(theme);
            CasinoWorld.EndMethod();
            CasinoWorld.Log($"SlotMachines: SET_THEME({theme}) called on scaleform");
        }

        private void SetBetScaleform()
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;
            CasinoWorld.BeginMethod(_slotScaleform, "SET_BET");
            CasinoWorld.AddInt(BetTiers[_betIndex]);
            CasinoWorld.EndMethod();
        }

        private void SetLastWinScaleform(int amount)
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;
            CasinoWorld.BeginMethod(_slotScaleform, "SET_LAST_WIN");
            CasinoWorld.AddInt(amount);
            CasinoWorld.EndMethod();
        }

        private void SetMessageScaleform(string text)
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;
            CasinoWorld.BeginMethod(_slotScaleform, "SET_MESSAGE");
            CasinoWorld.PushScaleformString(text);
            CasinoWorld.EndMethod();
        }

        private void DrawSlotScaleform()
        {
            if (!CasinoWorld.ScaleformLoaded(_slotScaleform)) return;

            // Draw using the named render target
            if (_namedRendertargetId != 0)
            {
                Function.Call(Hash.SET_TEXT_RENDER_ID, _namedRendertargetId);
                CasinoWorld.SetLargeRT(_slotScaleform, true);
                CasinoWorld.DrawScaleform(_slotScaleform, 0.401f, 0.09f, 0.805f, 0.195f);
                Function.Call(Hash.SET_TEXT_RENDER_ID, 0); // Reset to back buffer
            }
        }

        public void Shutdown()
        {
            try { if (_scene != 0) CasinoWorld.StopScene(_scene); } catch { }
            try { CasinoWorld.DeleteEntity(_machineProp); } catch { }
            try { CasinoWorld.ReleaseSound(_spinSound); } catch { }
            try { CasinoWorld.ReleaseSound(_winSound); } catch { }
            try { CasinoWorld.RemoveAnimDict(SlotsDict); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_slotScaleform); } catch { }
            try { Function.Call(Hash.RELEASE_NAMED_RENDERTARGET, "slot_machine"); } catch { }
            _scene = 0; _machineProp = 0; _state = State.Idle; _namedRendertargetId = 0;
        }
    }
}