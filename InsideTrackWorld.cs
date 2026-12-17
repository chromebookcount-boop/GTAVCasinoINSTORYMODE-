using System;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// In-world Diamond Casino Inside Track: the betting bar with its 16 native stool positions,
    /// the betting terminal marker props (vw_prop_vw_marker_01a/02a from casinoroulette.c),
    /// the authentic ANIM_CASINO_A@AMB@CASINO@GAMES@INSIDETRACK@* scene dictionaries, the
    /// dlc_vw_casino_inside_track_* sound banks, and the HORSE_RACING / casinoracing big-screen
    /// render target. Coordinates are literal values from _research\am_mp_casino.c.
    /// </summary>
    public sealed class InsideTrackWorld
    {
        private static readonly Lazy<InsideTrackWorld> _instance = new Lazy<InsideTrackWorld>(() => new InsideTrackWorld());
        public static InsideTrackWorld Instance => _instance.Value;

        private const string InsideTrackDictMale = "ANIM_CASINO_A@AMB@CASINO@GAMES@INSIDETRACK@MALE";
        private const string InsideTrackDictFemale = "ANIM_CASINO_A@AMB@CASINO@GAMES@INSIDETRACK@FEMALE";

        private const string BettingSingleSounds = "dlc_vw_casino_inside_track_betting_single_event_sounds";
        private const string BettingMainSounds = "dlc_vw_casino_inside_track_betting_main_event_sounds";
        private const string ComputerSounds = "dlc_vw_casino_inside_track_computer";

        // 16 betting-bar stool positions (am_mp_casino.c lines 459820-459865, verified literals)
        private static readonly Vector3[] _stools = new[]
        {
            new Vector3(1091.418f, 257.5440f, -52.2409f),
            new Vector3(1092.072f, 258.1984f, -52.2409f),
            new Vector3(1094.473f, 260.5995f, -52.2409f),
            new Vector3(1095.127f, 261.2540f, -52.2409f),
            new Vector3(1095.852f, 261.9780f, -52.2409f),
            new Vector3(1096.506f, 262.6327f, -52.2409f),
            new Vector3(1098.902f, 265.0287f, -52.2409f),
            new Vector3(1099.556f, 265.6830f, -52.2409f),
            new Vector3(1092.974f, 255.2110f, -52.2409f),
            new Vector3(1093.628f, 255.8650f, -52.2409f),
            new Vector3(1096.417f, 258.6552f, -52.2409f),
            new Vector3(1097.072f, 259.3090f, -52.2409f),
            new Vector3(1097.797f, 260.0340f, -52.2409f),
            new Vector3(1098.451f, 260.6878f, -52.2409f),
            new Vector3(1101.236f, 263.4730f, -52.2409f),
            new Vector3(1101.890f, 264.1270f, -52.2409f),
        };

        public static Vector3[] Stools => _stools;

        private const float PromptRange = 12f;

        private string _dict;
        private int _terminalProp;
        private int _announceSound = -1;
        private int _betScaleform;
        private int _screenScaleform;
        private int _instrScaleform;
        private int _scene;
        private int _stool;

        private enum State { Idle, Sitting, Betting, Race, Result }
        private State _state = State.Idle;
        private int _stateTime;

        private readonly Random _rng = new Random();

        // Race card: 6 runners with odds denominators (win payout = stake * odds)
        private static readonly string[] Horses =
            { "Thunder Roar", "Cape Comet", "Iron Bit", "Velvet Ash", "Night Ticket", "Bridle Sweep" };
        private static readonly int[] Odds = { 3, 4, 6, 8, 12, 20 };
        private int _pick;
        private int _bet = 100;

        public void Initialize()
        {
            // Select gender-appropriate anim dict based on player model
            int playerModel = Game.Player.Character.Model.Hash;
            bool isFemale = playerModel == CasinoWorld.Joaat("mp_f_freemode_01");
            _dict = isFemale ? InsideTrackDictFemale : InsideTrackDictMale;
            CasinoWorld.RequestAnimDict(_dict);

            int marker = CasinoWorld.Joaat("vw_prop_vw_marker_01a");
            CasinoWorld.RequestModel(marker);

            // Big-screen racing scaleforms (from decompiled am_mp_casino.c func_8715)
            // HORSE_RACING_CONSOLE = desk monitor, HORSE_RACING_WALL = big wall screen
            _screenScaleform = CasinoWorld.RequestScaleform("HORSE_RACING_CONSOLE");
            if (_screenScaleform == 0)
                _screenScaleform = CasinoWorld.RequestScaleform("HORSE_RACING_WALL");
            if (_screenScaleform == 0)
                _screenScaleform = CasinoWorld.RequestScaleform("casinoracing"); // legacy fallback

            _betScaleform = CasinoWorld.RequestScaleform("GENERIC_INSTRUCTIONAL_BUTTONS");
            _instrScaleform = CasinoWorld.RequestScaleform("instructional_buttons");
            CasinoWorld.Log("InsideTrack: dict + marker model + racing scaleform requested");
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

                int near = FindNearestStool(player);
                float dist = near >= 0 ? player.Position.DistanceTo(Stools[near]) : 999f;

                switch (_state)
            {
                case State.Idle:
                    if (near >= 0 && dist < PromptRange)
                    {
                        CasinoWorld.ShowHelp("Press ~INPUT_CONTEXT~ to place an ~y~Inside Track~w~ bet.");
                        if (dist < 3f && CasinoWorld.ContextJustPressed())
                            Sit(near, player);
                    }
                    break;

                case State.Sitting:
                    if (CasinoWorld.ScenePhase(_scene) >= 0.99f || Game.GameTime - _stateTime > 4000)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "idle", 16.0f, -4.0f, 5, 0, 1000f, 0);
                        _state = State.Betting;
                        _stateTime = Game.GameTime;
                        CasinoWorld.SoundFrontend("DLC_VW_CONTINUE", ComputerSounds);
                    }
                    break;

                case State.Betting:
                    CasinoWorld.ShowHelp("~INPUT_FRONTEND_LEFT~/~INPUT_FRONTEND_RIGHT~ pick horse - ~INPUT_CONTEXT~ ~y~BET~w~ - ~INPUT_FRONTEND_CANCEL~ leave");
                    if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.MoveLeftOnly))
                    {
                        _pick = (_pick - 1 + Horses.Length) % Horses.Length;
                    }
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.MoveRightOnly))
                    {
                        _pick = (_pick + 1) % Horses.Length;
                    }
                    else if (CasinoWorld.ContextJustPressed())
                    {
                        StartRace(player);
                    }
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendCancel))
                    {
                        StandUp(player);
                    }
                    break;

                case State.Race:
                    DrawRaceScreen();
                    if (Game.GameTime - _stateTime >= 6000)
                        ResolveRace(player);
                    break;

                case State.Result:
                    DrawResultScaleform();
                    if (Game.GameTime - _stateTime > 4000)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "idle", 16.0f, -4.0f, 5, 0, 1000f, 0);
                        _state = State.Betting;
                        _stateTime = Game.GameTime;
                    }
                    break;
            }
        }
        catch (Exception ex) { ModLogger.Error("InsideTrack.Update", ex); _state = State.Idle; }
        }

        private int FindNearestStool(Ped player)
        {
            int best = -1;
            float bestDist = 999f;
            for (int i = 0; i < Stools.Length; i++)
            {
                float d = player.Position.DistanceTo(Stools[i]);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        private void Sit(int stool, Ped player)
        {
            try
            {
                _stool = stool;
                Vector3 seat = Stools[stool];

                int marker = CasinoWorld.Joaat("vw_prop_vw_marker_01a");
                if (!CasinoWorld.ModelLoaded(marker))
                {
                    CasinoWorld.RequestModel(marker);
                    return;
                }

                if (_terminalProp == 0)
                {
                    // Terminal at the bar end of the stool row (Stools[15] per decompiled am_mp_casino.c)
                    Vector3 term = new Vector3(Stools[15].X - 1.4f, Stools[15].Y - 1.4f, -52.0f);
                    _terminalProp = CasinoWorld.CreateProp(marker, term, true);
                    CasinoWorld.ModelNoLongerNeeded(marker);
                }

                _scene = CasinoWorld.CreateScene(seat, new Vector3(0f, 0f, 45f), 2, false, false, 1f, 0f, 1f);
                CasinoWorld.AddPedToScene(player.Handle, _scene, _dict, "enter_left", 4f, -8f, 13, 16, 1000f, 0);
                CasinoWorld.StartScene(_scene);

                _state = State.Sitting;
                _stateTime = Game.GameTime;
                CasinoWorld.SoundFrontend("DLC_VW_RULES", BettingMainSounds);
                CasinoWorld.Log($"InsideTrack: player seated at betting stool {stool}");
            }
            catch (Exception ex) { ModLogger.Error("InsideTrack.Sit", ex); _state = State.Idle; }
        }

        private void StartRace(Ped player)
        {
            if (CasinoWorld.Chips < _bet)
            {
                GTA.UI.Screen.ShowSubtitle("~r~Not enough chips!~w~", 2000);
                return;
            }
            CasinoWorld.DeductChips(_bet);
            _announceSound = CasinoWorld.NewSoundId();
            CasinoWorld.PlaySoundFromCoord(_announceSound, "single_event", Stools[_stool], BettingSingleSounds);
            _state = State.Race;
            _stateTime = Game.GameTime;
            CasinoWorld.Log($"InsideTrack: bet {_bet} on {Horses[_pick]} (odds {Odds[_pick]}:1)");
        }

        private void ResolveRace(Ped player)
        {
            // Weighted winner: shorter odds win more often, matching Inside Track favourites
            int total = 0;
            for (int i = 0; i < Odds.Length; i++) total += Odds[Odds.Length - 1 - i];
            int roll = _rng.Next(total);
            int winner = 0;
            int acc = 0;
            for (int i = 0; i < Odds.Length; i++)
            {
                acc += Odds[Odds.Length - 1 - i];
                if (roll < acc) { winner = i; break; }
            }

            int payout = winner == _pick ? _bet * Odds[_pick] : 0;
            if (payout > 0)
            {
                CasinoWorld.AwardChips(payout);
                CasinoWorld.SoundFrontend("DLC_VW_CONTINUE", BettingMainSounds);
            }
            GTA.UI.Screen.ShowSubtitle(
                $"~y~INSIDE TRACK~w~ ~g~{Horses[winner]} wins~w~ — {(payout > 0 ? "+$ " + payout + " chips" : "~r~no payout~w~")}", 4000);

            _state = State.Result;
            _stateTime = Game.GameTime;
        }

        private void StandUp(Ped player)
        {
            CasinoWorld.StopScene(_scene);
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, player);
            _scene = 0;
            _state = State.Idle;
            CasinoWorld.ReleaseSound(_announceSound);
            _announceSound = -1;
            CasinoWorld.Log("InsideTrack: player left the betting bar");
        }

        // Big-screen render target on the betting bar wall
        private void DrawRaceScreen()
        {
            if (_screenScaleform != 0 && CasinoWorld.ScaleformLoaded(_screenScaleform))
            {
                CasinoWorld.SetLargeRT(_screenScaleform, true);
                CasinoWorld.DrawScaleform(_screenScaleform, 0.33f, 0.18f, 0.34f, 0.34f);
                return;
            }
            // Authentic scaleform fallback (instructional buttons), never a drawn box
            if (!CasinoWorld.ScaleformLoaded(_betScaleform)) return;
            CasinoWorld.BeginMethod(_betScaleform, "CLEAR_ALL");
            CasinoWorld.EndMethod();
            for (int i = 0; i < Horses.Length; i++)
            {
                CasinoWorld.BeginMethod(_betScaleform, "SET_DATA_SLOT");
                CasinoWorld.AddInt(i);
                CasinoWorld.PushScaleformString((i == _pick ? "~y~" : "~w~") + Horses[i] + " ~b~" + Odds[i] + ":1");
                CasinoWorld.AddBool(true);
                CasinoWorld.EndMethod();
            }
            CasinoWorld.BeginMethod(_betScaleform, "DRAW_INSTRUCTIONAL_BUTTONS");
            CasinoWorld.AddInt(0);
            CasinoWorld.EndMethod();
            CasinoWorld.DrawScaleformFullscreen(_betScaleform);
        }

        private void DrawResultScaleform()
        {
            if (!CasinoWorld.ScaleformLoaded(_instrScaleform)) return;
            CasinoWorld.BeginMethod(_instrScaleform, "CLEAR_ALL");
            CasinoWorld.EndMethod();
            CasinoWorld.BeginMethod(_instrScaleform, "SET_DATA_SLOT");
            CasinoWorld.AddInt(0);
            CasinoWorld.PushScaleformString("~y~Race result~w~");
            CasinoWorld.AddBool(true);
            CasinoWorld.EndMethod();
            CasinoWorld.BeginMethod(_instrScaleform, "DRAW_INSTRUCTIONAL_BUTTONS");
            CasinoWorld.AddInt(0);
            CasinoWorld.EndMethod();
            CasinoWorld.DrawScaleformFullscreen(_instrScaleform);
        }

        public void Shutdown()
        {
            try { if (_scene != 0) CasinoWorld.StopScene(_scene); } catch { }
            try { CasinoWorld.DeleteEntity(_terminalProp); } catch { }
            try { CasinoWorld.ReleaseSound(_announceSound); } catch { }
            try { CasinoWorld.RemoveAnimDict(_dict); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_screenScaleform); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_betScaleform); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_instrScaleform); } catch { }
            _scene = 0; _terminalProp = 0; _state = State.Idle;
        }
    }
}
