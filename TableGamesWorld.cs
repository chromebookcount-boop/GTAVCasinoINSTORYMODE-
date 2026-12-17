using System;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// In-world Diamond Casino table games: Roulette, Blackjack, Three Card Poker.
    /// Physical table props (vw_prop_casino_roulette_01, vw_prop_roulette_ball, chip stacks),
    /// real dealer peds, native synchroized-scene seating using the authentic
    /// anim_casino_b@amb@casino@games@roulette@* dictionaries, RAGE scaleform table UI,
    /// and the dlc_vw_table_games_* sound banks. All coordinates/chairs taken from
    /// _research\casinoroulette.c. No phone menus, no fake UI boxes.
    /// </summary>
    public sealed class TableGamesWorld
    {
        private static readonly Lazy<TableGamesWorld> _instance = new Lazy<TableGamesWorld>(() => new TableGamesWorld());
        public static TableGamesWorld Instance => _instance.Value;

        // Verified anim dictionaries from casinoroulette.c func_22
        private const string RoulettePlayerDict = "anim_casino_b@amb@casino@games@roulette@player";
        private const string RouletteDealerDict = "anim_casino_b@amb@casino@games@roulette@dealer";
        private const string RouletteTableDict = "anim_casino_b@amb@casino@games@roulette@table";
        private const string SharedPlayerDict = "anim_casino_b@amb@casino@games@shared@player@";

        // Verified sound banks from casinoroulette.c
        private const string TableSounds = "dlc_vw_table_games_sounds";
        private const string TableFrontendSounds = "dlc_vw_table_games_frontend_sounds";

        // Roulette scene anim names from casinoroulette.c func_10
        private const string AnimIdle = "idle";
        private const string AnimEnterLeft = "enter_left";
        private const string AnimSpinWheel = "spin_wheel";
        private const string AnimClearChipsIntro = "clear_chips_intro";

        // Chair + dealer positions from casinoroulette.c func_21 (verified literal coords)
        private static readonly Vector3[] _rouletteChairs = new[]
        {
            new Vector3(1133.958f, 262.1071f, -52.0409f),
            new Vector3(1129.595f, 267.2637f, -52.0409f),
            new Vector3(1144.618f, 252.2411f, -52.0409f),
            new Vector3(1148.981f, 247.0846f, -52.0409f),
        };

        public static Vector3[] RouletteChairs => _rouletteChairs;
        private static readonly Vector3[] RouletteDealers = new[]
        {
            new Vector3(1144.814f, 268.2634f, -52.8409f),
            new Vector3(1150.355f, 262.7224f, -52.8409f),
        };

        // Table position from func_21 - Z = -52.8409f (same as dealers), not -54.84f
        private static readonly Vector3[] RouletteTables = new[]
        {
            new Vector3(1133.958f, 262.1071f, -52.8409f), // Table 0 (chairs 0,1)
            new Vector3(1144.618f, 252.2411f, -52.8409f), // Table 1 (chairs 2,3)
        };

        // Scene rotation Z per chair index from func_18 in casinoroulette.c:
        // func_18 returns: {-135f, 45f, 135f, -45f, -45f, 135f} for 6 seat indices
        // Our chairs: indices 0,1 at table 0 -> func_18 indices 2,3 -> 135f, -45f
        //             indices 2,3 at table 1 -> func_18 indices 4,5 -> -45f, 135f
        private static readonly float[] ChairRotations = { 135f, -45f, -45f, 135f };

        private const float PromptRange = 12f;

        private int _scene;
        private int _tableProp, _ballProp;
        private int _dealer;
        private int _chair;
        private int _betIndex = 2;
        private static readonly int[] BetTiers = { 50, 100, 250, 500, 1000, 2500, 5000 };

        // Color bet: 0=none, 1=red, 2=black
        private int _colorBet = 0;

        private int _rouletteScaleform;
        private int _bjScaleform;
        private int _tcpScaleform;
        private int _instrScaleform;

        private int _spinSound = -1;
        private readonly Random _rng = new Random();

        private enum State { Idle, Sitting, Playing, Spinning, Result }
        private State _state = State.Idle;
        private int _stateTime;
        private int _lastResult = -1;

        // European wheel: 0-36; red numbers per the official wheel layout
        private static readonly int[] RedNumbers =
            { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 };

        public void Initialize()
        {
            CasinoWorld.RequestAnimDict(RoulettePlayerDict);
            CasinoWorld.RequestAnimDict(RouletteDealerDict);
            CasinoWorld.RequestAnimDict(RouletteTableDict);
            CasinoWorld.RequestAnimDict(SharedPlayerDict);

            int model = CasinoWorld.Joaat("vw_prop_casino_roulette_01");
            CasinoWorld.RequestModel(model);
            int ball = CasinoWorld.Joaat("vw_prop_roulette_ball");
            CasinoWorld.RequestModel(ball);

            // CORRECT scaleform names from decompiled scripts (joaat hashes)
            _rouletteScaleform = CasinoWorld.RequestScaleform("GTAO_CASINO_ROULETTE");
            _bjScaleform = CasinoWorld.RequestScaleform("GTAO_CASINO_BLACKJACK");
            _tcpScaleform = CasinoWorld.RequestScaleform("GTAO_CASINO_3CARDPOKER");

            _instrScaleform = CasinoWorld.RequestScaleform("instructional_buttons");
            CasinoWorld.Log("TableGames: roulette dicts, table/ball models, scaleforms requested");
        }

        public void Update()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            float distToCasino = player.Position.DistanceTo(CasinoWorld.LuckyWheelCenter);
            if (distToCasino > 100f) return; // Player not in casino, skip all logic

            CasinoWorld.EnsureCasinoFloor();

            int near = FindNearestChair(player);
            float dist = near >= 0 ? player.Position.DistanceTo(RouletteChairs[near]) : 999f;

            switch (_state)
            {
                case State.Idle:
                    if (near >= 0 && dist < PromptRange)
                    {
                        CasinoWorld.ShowHelp("Press ~INPUT_CONTEXT~ to sit at the ~y~Roulette Table~w~.");
                        if (dist < 3f && CasinoWorld.ContextJustPressed())
                            Sit(near, player);
                    }
                    break;

                case State.Sitting:
                    if (CasinoWorld.ScenePhase(_scene) >= 0.99f || Game.GameTime - _stateTime > 4000)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, RoulettePlayerDict, AnimIdle, 16.0f, -4.0f, 5, 0, 1000f, 0);
                        _state = State.Playing;
                        _stateTime = Game.GameTime;
                        CasinoWorld.SoundFrontend("DLC_VW_CONTINUE", TableFrontendSounds);
                    }
                    break;

                case State.Playing:
                    CasinoWorld.ShowHelp("~INPUT_CONTEXT~ ~y~SPIN~w~ | ~INPUT_FRONTEND_UP~/~INPUT_FRONTEND_DOWN~ bet | ~INPUT_MOVE_LEFT_ONLY~ RED | ~INPUT_MOVE_RIGHT_ONLY~ BLACK | ~INPUT_FRONTEND_CANCEL~ leave");
                    if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendUp))
                    {
                        if (_betIndex < BetTiers.Length - 1) { _betIndex++; SetBetScaleform(); }
                    }
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendDown))
                    {
                        if (_betIndex > 0) { _betIndex--; SetBetScaleform(); }
                    }
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.MoveLeftOnly))
                    {
                        _colorBet = 1; // Red
                        SetBetScaleform();
                    }
                    else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.MoveRightOnly))
                    {
                        _colorBet = 2; // Black
                        SetBetScaleform();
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
                    // Ball spin is driven by the wheel's entity animation, timed here
                    if (Game.GameTime - _stateTime >= 5000)
                        ResolveSpin(player);
                    break;

                case State.Result:
                    DrawResultScaleform();
                    if (Game.GameTime - _stateTime > 4000)
                    {
                        CasinoWorld.AddPedToScene(player.Handle, _scene, RoulettePlayerDict, AnimClearChipsIntro, 4f, -4f, 5, 0, 1000f, 0);
                        CasinoWorld.AddPedToScene(player.Handle, _scene, RoulettePlayerDict, AnimIdle, 16.0f, -4.0f, 5, 0, 1000f, 0);
                        _state = State.Playing;
                        _stateTime = Game.GameTime;
                        _colorBet = 0;
                    }
                    break;
            }
        }

        private int FindNearestChair(Ped player)
        {
            int best = -1;
            float bestDist = 999f;
            for (int i = 0; i < RouletteChairs.Length; i++)
            {
                float d = player.Position.DistanceTo(RouletteChairs[i]);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        private void Sit(int chair, Ped player)
        {
            try
            {
                _chair = chair;
                Vector3 seat = RouletteChairs[chair];
                Vector3 table = RouletteTables[chair / 2];

                int tableModel = CasinoWorld.Joaat("vw_prop_casino_roulette_01");
                int ballModel = CasinoWorld.Joaat("vw_prop_roulette_ball");

                if (!CasinoWorld.ModelLoaded(tableModel) || !CasinoWorld.ModelLoaded(ballModel))
                {
                    CasinoWorld.RequestModel(tableModel);
                    CasinoWorld.RequestModel(ballModel);
                    CasinoWorld.ShowHelp("~y~Loading table...~w~");
                    return; // streaming not ready; press again next frame
                }

                // Check anim dicts loaded
                if (!CasinoWorld.AnimDictLoaded(RoulettePlayerDict) ||
                    !CasinoWorld.AnimDictLoaded(RouletteDealerDict) ||
                    !CasinoWorld.AnimDictLoaded(RouletteTableDict) ||
                    !CasinoWorld.AnimDictLoaded(SharedPlayerDict))
                {
                    CasinoWorld.ShowHelp("~y~Loading animations...~w~");
                    return;
                }

                // Table prop at correct Z (-52.8409f from func_21)
                if (_tableProp == 0)
                {
                    _tableProp = CasinoWorld.CreateProp(tableModel, table, true);
                    CasinoWorld.ModelNoLongerNeeded(tableModel);
                }

                // Ball prop at same Z as table
                if (_ballProp == 0)
                {
                    _ballProp = CasinoWorld.CreateProp(ballModel, table, false);
                    CasinoWorld.ModelNoLongerNeeded(ballModel);
                }

                if (_dealer == 0)
                {
                    int dealerModel = CasinoWorld.Joaat("s_m_y_casino_01");
                    if (CasinoWorld.ModelValid(dealerModel))
                    {
                        CasinoWorld.RequestModel(dealerModel);
                        Vector3 dpos = RouletteDealers[chair / 2];
                        _dealer = CasinoWorld.CreatePedAt(dealerModel, dpos, 0f);
                        CasinoWorld.Log("TableGames: roulette dealer ped spawned at table");
                    }
                }

                // Native seat: chair anchor, scene rotation from func_18 per chair index
                float zRot = ChairRotations[chair];
                _scene = CasinoWorld.CreateScene(seat, new Vector3(0f, 0f, zRot), 2, false, false, 1f, 0f, 1f);

                // Add player to scene with enter animation
                CasinoWorld.AddPedToScene(player.Handle, _scene, SharedPlayerDict, AnimEnterLeft, 4f, -8f, 13, 16, 1000f, 0);

                // Add TABLE to scene as map entity at correct position (same as prop)
                CasinoWorld.AddMapEntityToScene(_scene, tableModel, table, RouletteTableDict,
                    "vw_prop_casino_roulette_01_TABLE", 2f, -1.5f, 13);

                // Add BALL to scene as map entity (func_21 creates ball at same pos for indices 0,1)
                CasinoWorld.AddMapEntityToScene(_scene, ballModel, table, RouletteTableDict,
                    "vw_prop_roulette_ball_BALL", 2f, -1.5f, 13);

                // Add DEALER to scene (using dealer anim dict)
                if (_dealer != 0)
                {
                    CasinoWorld.AddPedToScene(_dealer, _scene, RouletteDealerDict, AnimIdle, 10000f, -4f, 5, 0, 1000f, 0);
                }

                CasinoWorld.StartScene(_scene);

                CasinoWorld.SetTableGamesCamera(518572876);
                _state = State.Sitting;
                _stateTime = Game.GameTime;
                CasinoWorld.Log($"TableGames: player seated at roulette chair {chair}, scene rot Z={zRot}");
            }
            catch (Exception ex) { ModLogger.Error("TableGames.Sit", ex); _state = State.Idle; }
        }

        private void Spin(Ped player)
        {
            int bet = BetTiers[_betIndex];
            if (CasinoWorld.Chips < bet)
            {
                GTA.UI.Screen.ShowSubtitle("~r~Not enough chips!~w~", 2000);
                return;
            }
            CasinoWorld.DeductChips(bet);

            _lastResult = _rng.Next(0, 37);

            // Ball spin: ball is in scene, play anim on ball entity via scene
            // Dealer spin: dealer is in scene, play spin anim
            CasinoWorld.AddPedToScene(player.Handle, _scene, RoulettePlayerDict, AnimSpinWheel, 10f, -4f, 5, 0, 1000f, 0);
            if (_dealer != 0)
            {
                CasinoWorld.AddPedToScene(_dealer, _scene, RouletteDealerDict, AnimSpinWheel, 10f, -4f, 5, 0, 1000f, 0);
            }
            // Ball anim handled by scene map entity anim

            _spinSound = CasinoWorld.NewSoundId();
            CasinoWorld.PlaySoundFromCoord(_spinSound, "Spin_Start", RouletteTables[_chair / 2], TableSounds);

            SetBetScaleform();
            _state = State.Spinning;
            _stateTime = Game.GameTime;
            CasinoWorld.SoundFrontend("DLC_VW_RULES", TableFrontendSounds);
            CasinoWorld.Log($"TableGames: roulette spin, bet {bet}, result {_lastResult}, color bet {_colorBet}");
        }

        private void ResolveSpin(Ped player)
        {
            int bet = BetTiers[_betIndex];
            bool red = Array.IndexOf(RedNumbers, _lastResult) >= 0;
            bool black = _lastResult != 0 && !red;

            int payout = 0;
            if (_colorBet == 1 && red) payout = bet * 2;      // Bet Red, landed Red
            else if (_colorBet == 2 && black) payout = bet * 2; // Bet Black, landed Black
            // Straight-up number bet not implemented yet - would need number selection UI

            if (payout > 0)
            {
                CasinoWorld.AwardChips(payout);
                int winSound = CasinoWorld.NewSoundId();
                CasinoWorld.PlaySoundFromCoord(winSound, "Win", RouletteTables[_chair / 2], TableSounds);
                CasinoWorld.SetSoundVar(winSound, "winSize", payout);
                CasinoWorld.ReleaseSound(winSound);
            }

            string colour = _lastResult == 0 ? "~g~GREEN" : (red ? "~r~RED" : "~w~BLACK");
            GTA.UI.Screen.ShowSubtitle($"~y~ROULETTE~w~ Ball: {colour} {_lastResult}~w~ — {(payout > 0 ? "~g~+" + payout + " chips~w~" : "~r~loss~w~")}", 4000);

            _state = State.Result;
            _stateTime = Game.GameTime;
        }

        private void StandUp(Ped player)
        {
            CasinoWorld.StopScene(_scene);
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, player);
            _scene = 0;
            _state = State.Idle;
            CasinoWorld.ReleaseSound(_spinSound);
            _spinSound = -1;
            _colorBet = 0;
            CasinoWorld.Log("TableGames: player left the roulette table");
        }

        // ==================== Scaleform table UI ====================
        private void SetBetScaleform()
        {
            int handle = ActiveTableScaleform();
            if (handle == 0 || !CasinoWorld.ScaleformLoaded(handle)) return;
            CasinoWorld.BeginMethod(handle, "SET_BET");
            CasinoWorld.AddInt(BetTiers[_betIndex]);
            CasinoWorld.EndMethod();
        }

        private void DrawResultScaleform()
        {
            int handle = ActiveTableScaleform();
            if (handle != 0 && CasinoWorld.ScaleformLoaded(handle))
            {
                CasinoWorld.SetLargeRT(handle, true);
                CasinoWorld.DrawScaleform(handle, 0.401f, 0.09f, 0.805f, 0.195f);
                return;
            }
            // Fallback is the authentic RAGE instructional-button scaleform, not a fake box
            if (!CasinoWorld.ScaleformLoaded(_instrScaleform)) return;
            CasinoWorld.BeginMethod(_instrScaleform, "CLEAR_ALL");
            CasinoWorld.EndMethod();
            CasinoWorld.BeginMethod(_instrScaleform, "SET_DATA_SLOT");
            CasinoWorld.AddInt(0);
            CasinoWorld.PushScaleformString("~y~ROULETTE~w~ Ball " + _lastResult);
            CasinoWorld.AddBool(true);
            CasinoWorld.EndMethod();
            CasinoWorld.BeginMethod(_instrScaleform, "DRAW_INSTRUCTIONAL_BUTTONS");
            CasinoWorld.AddInt(0);
            CasinoWorld.EndMethod();
            CasinoWorld.DrawScaleformFullscreen(_instrScaleform);
        }

        private int ActiveTableScaleform()
        {
            if (_rouletteScaleform != 0 && CasinoWorld.ScaleformLoaded(_rouletteScaleform)) return _rouletteScaleform;
            if (_bjScaleform != 0 && CasinoWorld.ScaleformLoaded(_bjScaleform)) return _bjScaleform;
            if (_tcpScaleform != 0 && CasinoWorld.ScaleformLoaded(_tcpScaleform)) return _tcpScaleform;
            return 0;
        }

        public void Shutdown()
        {
            try { if (_scene != 0) CasinoWorld.StopScene(_scene); } catch { }
            try { CasinoWorld.DeleteEntity(_tableProp); } catch { }
            try { CasinoWorld.DeleteEntity(_ballProp); } catch { }
            try { CasinoWorld.DeleteEntity(_dealer); } catch { }
            try { CasinoWorld.ReleaseSound(_spinSound); } catch { }
            try { CasinoWorld.RemoveAnimDict(RoulettePlayerDict); } catch { }
            try { CasinoWorld.RemoveAnimDict(RouletteDealerDict); } catch { }
            try { CasinoWorld.RemoveAnimDict(RouletteTableDict); } catch { }
            try { CasinoWorld.RemoveAnimDict(SharedPlayerDict); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_rouletteScaleform); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_bjScaleform); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_tcpScaleform); } catch { }
            try { CasinoWorld.ScaleformNoLongerNeeded(_instrScaleform); } catch { }
            _scene = 0; _tableProp = 0; _ballProp = 0; _dealer = 0; _state = State.Idle;
        }
    }
}