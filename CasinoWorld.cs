using System;
using System.Runtime.ExceptionServices;
using GTA;
using GTA.Native;
using GTA.Math;

namespace GTAMod
{
    /// <summary>
    /// Shared in-world casino infrastructure. Every native here is verified against the local
    /// SHVDN3 stub whitelist (_probe\natives_whitelist.txt). Natives absent from the stub
    /// (SET_PED_SCENARIO, TASK_FACE_ENTITY, SET_PED_IN_VEHICLE, SET_TIME_ACCELERATION,
    /// BEGIN_SCALEFORM_MOVIE, SET_HELP_TEXT_THIS_FRAME, HIDE_CONTROL_ACTIONS, TOGGLE_LOADING_SCREEN,
    /// SET_PED_INNER_MONEY, DETACH_ENTITY_FROM_ENTITY, CREATE_COPY_OBJECT...) are never called.
    /// </summary>
    public static class CasinoWorld
    {
        // ==================== JOAAT ====================
        public static int Joaat(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            uint hash = 0;
            string lower = s.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                if (c >= 65 && c <= 90) c += (char)32; // to lower
                hash += c;
                hash += (hash << 10);
                hash ^= (hash >> 6);
            }
            hash += (hash << 3);
            hash ^= (hash >> 11);
            hash += (hash << 15);
            return (int)(uint)hash;
        }

        // ==================== CASINO FLOOR GEOMETRY (from decompiled scripts) ====================
        public static readonly Vector3 LuckyWheelCenter = new Vector3(1111.052f, 229.8579f, -49.133f);
        public static readonly Vector3 LuckyWheelStandPos = new Vector3(1111.052f, 229.8492f, -50.6409f); // func_57() from casino_lucky_wheel.c
        public static readonly Vector3 CasinoFloorAnchor = new Vector3(1109.0f, 222.0f, -50.0f);

        // Slot chair / machine positions from am_mp_casino.c (rows 396905-397038)
        public static readonly Vector3[] SlotChairs = new[]
        {
            new Vector3(1133.880f, 283.9945f, -52.0408f),
            new Vector3(1133.876f, 282.2459f, -52.0408f),
            new Vector3(1133.882f, 280.4929f, -52.0408f),
            new Vector3(1133.880f, 278.7442f, -52.0408f),
        };
        public static readonly Vector3[] SlotMachines = new[]
        {
            new Vector3(1135.343f, 284.0038f, -52.0315f),
            new Vector3(1135.343f, 282.2517f, -52.0376f),
            new Vector3(1135.343f, 280.5041f, -52.0385f),
            new Vector3(1135.343f, 278.7537f, -52.0343f),
        };

        public const int GamingFloorRoomHash = 0; // resolved at runtime; see EnsureCasinoFloor()

        // ==================== INTERIOR / ROOM ====================
        private static int _interiorKey;
        private static int _roomKey;
        private static bool _modelsRequested;
        private static bool _interiorActivated;
        private static bool _exteriorActivated;
        private static bool _exteriorPedsSpawned;
        private static bool _interiorPedsSpawned;

        // Public read-only access for other modules
        public static bool InteriorActivated => _interiorActivated;
        public static bool ModelsRequested => _modelsRequested;
        public static bool ExteriorActivated => _exteriorActivated;

        // Valet positions at casino entrance (Diamond Casino entrance coords: 925, 45, 81)
        // From am_mp_casino_valet_garage.c - valet stand positions near entrance
        private static readonly Vector3[] ValetPositions = new[]
        {
            new Vector3(928.5f, 48.2f, 80.9f),  // Valet stand 1 (left side of entrance)
            new Vector3(932.1f, 46.8f, 80.9f),  // Valet stand 2 (right side of entrance)
        };

        // Valet heading: facing the driveway (toward street)
        private const float ValetHeading = 350f;

        // Dealer positions (Blackjack/Roulette/3-Card Poker tables) - model: S_M_Y_Casino_01
        private static readonly (Vector3 pos, float heading, string model)[] DealerPositions = new[]
        {
            (new Vector3(1115.2f, 235.8f, -50.6f), 160f, "S_M_Y_Casino_01"),
            (new Vector3(1118.5f, 238.1f, -50.6f), 340f, "S_M_Y_Casino_01"),
            (new Vector3(1122.0f, 230.5f, -50.6f), 250f, "S_M_Y_Casino_01"),
        };

        // Security positions - model: S_M_M_Security_01 (standard security guard, works on all builds)
        private static readonly (Vector3 pos, float heading, string model)[] SecurityPositions = new[]
        {
            (new Vector3(1105.0f, 225.0f, -50.6f), 70f, "S_M_M_Security_01"),
            (new Vector3(1135.0f, 260.0f, -50.6f), 250f, "S_M_M_Security_01"),
        };

        // Waitress positions - model: S_F_Y_Casino_01
        private static readonly (Vector3 pos, float heading, string model)[] WaitressPositions = new[]
        {
            (new Vector3(1125.0f, 240.0f, -50.6f), 180f, "S_F_Y_Casino_01"),
            (new Vector3(1100.0f, 215.0f, -50.6f), 0f, "S_F_Y_Casino_01"),
        };

        // Additional casino patrons (ambient NPCs) - from am_casino_peds.c
        private static readonly (Vector3 pos, float heading, string model, string scenario)[] PatronPositions = new[]
        {
            (new Vector3(1110.0f, 228.0f, -50.6f), 90f, "S_M_Y_Casino_01", "WORLD_HUMAN_STAND_MOBILE"),
            (new Vector3(1120.0f, 232.0f, -50.6f), 180f, "S_M_Y_Casino_01", "WORLD_HUMAN_STAND_MOBILE"),
            (new Vector3(1130.0f, 240.0f, -50.6f), 270f, "S_M_Y_Casino_01", "WORLD_HUMAN_STAND_MOBILE"),
            (new Vector3(1105.0f, 220.0f, -50.6f), 0f, "S_F_Y_Casino_01", "WORLD_HUMAN_STAND_MOBILE"),
            (new Vector3(1140.0f, 250.0f, -50.6f), 45f, "S_M_Y_Casino_01", "WORLD_HUMAN_STAND_MOBILE"),
            (new Vector3(1112.0f, 245.0f, -50.6f), 135f, "S_M_Y_Casino_01", "WORLD_HUMAN_HANG_OUT_STREET"),
        };

        // Separate activation functions for exterior (call from anywhere) and interior (call when inside)
        public static void ActivateExterior()
        {
            try
            {
                if (_exteriorActivated) return;
                int extInterior = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, 925f, 45f, 81f); // Casino entrance
                if (extInterior != 0)
                {
                    // Exterior entity sets
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, extInterior, "casino_valet");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, extInterior, "casino_entrance");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, extInterior, "casino_signage");
                    // Penthouse/customer service exterior
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, extInterior, "casino_penthouse");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, extInterior, "casino_vip");
                    Function.Call(Hash.REFRESH_INTERIOR, extInterior);
                    _exteriorActivated = true;
                    ModLogger.Info($"CasinoWorld: Activated exterior entity sets for interior {extInterior}");

                    // Spawn valet peds immediately when exterior activates
                    SpawnExteriorPeds();
                }
                else
                {
                    ModLogger.Info("CasinoWorld: No exterior interior found at entrance coords");
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.ActivateExterior", ex); }
        }

        // State machine for non-blocking valet spawning
        private static int _valetSpawnStage = 0;
        private static int _valetModel = 0;
        private static string _valetIntroDict = "anim@amb@casino@valet@intro@";
        private static string _valetIdleDict = "anim@amb@casino@valet@base@";
        private static string _valetIdleAnim = "base";

        public static void SpawnExteriorPeds()
        {
            try
            {
                if (_exteriorPedsSpawned) return;

                // Spawn valet peds - non-blocking state machine
                if (_valetModel == 0)
                {
                    _valetModel = Joaat("S_M_Y_Valet_01");
                    if (!ModelValid(_valetModel))
                    {
                        _exteriorPedsSpawned = true;
                        return;
                    }
                    RequestModel(_valetModel);
                    RequestAnimDict(_valetIntroDict);
                    RequestAnimDict(_valetIdleDict);
                    _valetSpawnStage = 1;
                    return;
                }

                if (_valetSpawnStage == 1)
                {
                    if (!ModelLoaded(_valetModel) || !AnimDictLoaded(_valetIntroDict) || !AnimDictLoaded(_valetIdleDict)) return;
                    _valetSpawnStage = 2;
                    return;
                }

                if (_valetSpawnStage == 2)
                {
                    foreach (var pos in ValetPositions)
                    {
                        int ped = CreatePedAt(_valetModel, pos, ValetHeading);
                        if (ped != 0)
                        {
                            // Play valet intro animation, then transition to idle
                            Function.Call(Hash.TASK_PLAY_ANIM, ped, _valetIntroDict, "intro_s_m_y_valet_01", 8.0f, -8.0f, -1, 1, 0f, false, false, false);
                            Function.Call(Hash.FORCE_PED_AI_AND_ANIMATION_UPDATE, ped);

                            // After intro, play looping idle (valet waiting with clipboard/phone)
                            // Use a delayed task sequence
                            Function.Call(Hash.TASK_PLAY_ANIM, ped, _valetIdleDict, _valetIdleAnim, 8.0f, -8.0f, -1, 1, 0f, false, false, false);
                        }
                    }
                    ModelNoLongerNeeded(_valetModel);
                    RemoveAnimDict(_valetIntroDict);
                    // Keep idle dict loaded for continuous looping
                    ModLogger.Info($"CasinoWorld: Spawned {ValetPositions.Length} valet peds at entrance with idle anim");
                    _exteriorPedsSpawned = true;
                    _valetModel = 0;
                    _valetSpawnStage = 0;
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.SpawnExteriorPeds", ex); }
        }

        public static void EnsureCasinoFloor()
        {
            try
            {
                Ped p = Game.Player.Character;
                if (p == null || !p.Exists()) return;
                Vector3 pos = p.Position;

                // Check if player is inside casino interior (near Lucky Wheel center)
                float distToCasino = pos.DistanceTo(LuckyWheelCenter);
                if (distToCasino > 100f) return; // Player not in casino interior, skip interior logic

                // Ensure exterior is also activated (safe to call multiple times)
                ActivateExterior();

                if (_interiorKey == 0)
                {
                    int interior = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, pos.X, pos.Y, pos.Z);
                    if (interior != 0)
                    {
                        _interiorKey = interior;
                        Function.Call(Hash.PIN_INTERIOR_IN_MEMORY, interior);
                        ModLogger.Info($"CasinoWorld: Found interior {interior} at player pos");
                    }
                    else
                    {
                        ModLogger.Info("CasinoWorld: No interior found at player pos, trying casino entrance coords");
                        // Try the known casino interior coordinates
                        interior = Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, 1100f, 220f, -50f);
                        if (interior != 0)
                        {
                            _interiorKey = interior;
                            Function.Call(Hash.PIN_INTERIOR_IN_MEMORY, interior);
                            ModLogger.Info($"CasinoWorld: Found interior {interior} at casino coords");
                        }
                        else
                        {
                            return; // Not in an interior yet
                        }
                    }
                }

                // Activate interior entity sets (these make the floor/rooms solid)
                if (_interiorKey != 0 && !_interiorActivated)
                {
                    // Entity set names from decompiled casino scripts (casino_entities.ymt)
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_main");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_garage");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_carpark");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_penthouse");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_vip");
                    Function.Call(Hash.ACTIVATE_INTERIOR_ENTITY_SET, _interiorKey, "casino_gaming_floor");
                    Function.Call(Hash.REFRESH_INTERIOR, _interiorKey);
                    _interiorActivated = true;
                    ModLogger.Info($"CasinoWorld: Activated interior entity sets + REFRESH_INTERIOR for interior {_interiorKey}");

                    // Create wheel props now that interior is activated
                    LuckyWheelWorld.Instance.CreateWheelPropsIfNeeded();
                }

                // Spawn interior NPCs (dealers, security, waitresses) after activation
                if (_interiorActivated && !_interiorPedsSpawned)
                {
                    SpawnInteriorPeds();
                    // State machine sets _interiorPedsSpawned = true internally when done
                }

                // Continue exterior ped state machine (valet) - runs regardless of player position
                if (_exteriorActivated && !_exteriorPedsSpawned)
                {
                    SpawnExteriorPeds();
                }

                if (_interiorKey != 0 && !_modelsRequested)
                {
                    _roomKey = Joaat("rm_GamingFloor_01");
                    if (_roomKey != 0)
                    {
                        Function.Call(Hash.REQUEST_MODELS_IN_ROOM, _interiorKey, _roomKey);
                        _modelsRequested = true;
                        ModLogger.Info($"CasinoWorld: Requested models in room {_roomKey} for interior {_interiorKey}");
                    }
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.EnsureCasinoFloor", ex); }
        }

        // State machine for non-blocking interior ped spawning
        private static int _interiorPedStage = 0;
        private static int _dealerModel = 0;
        private static int _securityModel = 0;
        private static int _waitressModel = 0;
        private static int _patronModel = 0;
        private static int _patronModelF = 0;
        private static int _dealerSpawned = 0;
        private static int _securitySpawned = 0;
        private static int _waitressSpawned = 0;
        private static int _patronSpawned = 0;

        private static void SpawnInteriorPeds()
        {
            try
            {
                // Stage 0: Request all models
                if (_interiorPedStage == 0)
                {
                    if (DealerPositions.Length > 0)
                    {
                        string dealerModelName = DealerPositions[0].model;
                        _dealerModel = Joaat(dealerModelName);
                        if (ModelValid(_dealerModel)) RequestModel(_dealerModel);
                    }
                    // Security uses standard security guard model
                    _securityModel = Joaat("S_M_M_Security_01");
                    if (ModelValid(_securityModel)) RequestModel(_securityModel);
                    if (WaitressPositions.Length > 0)
                    {
                        string waitressModelName = WaitressPositions[0].model;
                        _waitressModel = Joaat(waitressModelName);
                        if (ModelValid(_waitressModel)) RequestModel(_waitressModel);
                    }
                    // Patrons use S_M_Y_Casino_01 and S_F_Y_Casino_01
                    _patronModel = Joaat("S_M_Y_Casino_01");
                    if (ModelValid(_patronModel)) RequestModel(_patronModel);
                    _patronModelF = Joaat("S_F_Y_Casino_01");
                    if (ModelValid(_patronModelF)) RequestModel(_patronModelF);
                    _interiorPedStage = 1;
                    ModLogger.Info("CasinoWorld: Interior ped models requested");
                    return;
                }

                // Stage 1: Wait for all models to load
                if (_interiorPedStage == 1)
                {
                    bool dealerReady = _dealerModel == 0 || ModelLoaded(_dealerModel);
                    bool securityReady = _securityModel == 0 || ModelLoaded(_securityModel);
                    bool waitressReady = _waitressModel == 0 || ModelLoaded(_waitressModel);
                    bool patronReady = (_patronModel == 0 || ModelLoaded(_patronModel)) &&
                                      (_patronModelF == 0 || ModelLoaded(_patronModelF));

                    if (!dealerReady || !securityReady || !waitressReady || !patronReady)
                    {
                        // Log which models are still loading (once per second to avoid spam)
                        if (Game.GameTime % 1000 < 16)
                        {
                            ModLogger.Info($"CasinoWorld: Waiting for models - Dealer:{dealerReady} Security:{securityReady} Waitress:{waitressReady} Patron:{patronReady}");
                        }
                        return;
                    }

                    ModLogger.Info("CasinoWorld: All interior ped models loaded, spawning dealers...");
                    _interiorPedStage = 2;
                    return;
                }

                // Stage 2: Spawn dealers
                if (_interiorPedStage == 2 && _dealerSpawned < DealerPositions.Length)
                {
                    if (_dealerModel != 0 && ModelLoaded(_dealerModel))
                    {
                        var pos = DealerPositions[_dealerSpawned];
                        int ped = CreatePedAt(_dealerModel, pos.pos, pos.heading);
                        if (ped != 0)
                        {
                            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, ped, "WORLD_HUMAN_CASINO_DEALER", 0, true);
                        }
                        _dealerSpawned++;
                    }
                    return;
                }

                // Stage 3: Spawn security
                if (_interiorPedStage == 3 || (_interiorPedStage == 2 && _dealerSpawned >= DealerPositions.Length))
                {
                    if (_interiorPedStage == 2)
                    {
                        ModLogger.Info($"CasinoWorld: All {DealerPositions.Length} dealers spawned, spawning security...");
                    }
                    _interiorPedStage = 3;
                    if (_securitySpawned < SecurityPositions.Length)
                    {
                        if (_securityModel != 0 && ModelLoaded(_securityModel))
                        {
                            var pos = SecurityPositions[_securitySpawned];
                            int ped = CreatePedAt(_securityModel, pos.pos, pos.heading);
                            if (ped != 0)
                            {
                                Function.Call(Hash.TASK_STAND_STILL, ped, -1);
                            }
                            _securitySpawned++;
                        }
                    }
                    else
                    {
                        ModLogger.Info($"CasinoWorld: All {SecurityPositions.Length} security spawned, spawning waitresses...");
                        _interiorPedStage = 4;
                    }
                    return;
                }

                // Stage 4: Spawn waitresses
                if (_interiorPedStage == 4 && _waitressSpawned < WaitressPositions.Length)
                {
                    if (_waitressModel != 0 && ModelLoaded(_waitressModel))
                    {
                        var pos = WaitressPositions[_waitressSpawned];
                        int ped = CreatePedAt(_waitressModel, pos.pos, pos.heading);
                        if (ped != 0)
                        {
                            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, ped, "WORLD_HUMAN_CASINO_WAITRESS", 0, true);
                        }
                        _waitressSpawned++;
                    }
                    return;
                }

                // Stage 5: Spawn patrons (ambient casino guests)
                if (_interiorPedStage == 5 || (_interiorPedStage == 4 && _waitressSpawned >= WaitressPositions.Length))
                {
                    if (_interiorPedStage == 4)
                    {
                        ModLogger.Info($"CasinoWorld: All {WaitressPositions.Length} waitresses spawned, spawning patrons...");
                    }
                    _interiorPedStage = 5;
                    if (_patronSpawned < PatronPositions.Length)
                    {
                        var patron = PatronPositions[_patronSpawned];
                        int modelToUse = Joaat(patron.model);
                        if (modelToUse != 0 && ModelLoaded(modelToUse))
                        {
                            int ped = CreatePedAt(modelToUse, patron.pos, patron.heading);
                            if (ped != 0)
                            {
                                Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, ped, patron.scenario, 0, true);
                            }
                            _patronSpawned++;
                        }
                    }
                    else
                    {
                        // All done - mark as spawned so state machine doesn't restart
                        if (_dealerModel != 0) ModelNoLongerNeeded(_dealerModel);
                        if (_securityModel != 0) ModelNoLongerNeeded(_securityModel);
                        if (_waitressModel != 0) ModelNoLongerNeeded(_waitressModel);
                        if (_patronModel != 0) ModelNoLongerNeeded(_patronModel);
                        if (_patronModelF != 0) ModelNoLongerNeeded(_patronModelF);

                        ModLogger.Info($"CasinoWorld: Spawned {_dealerSpawned} dealers, {_securitySpawned} security, {_waitressSpawned} waitresses, {_patronSpawned} patrons");
                        _interiorPedsSpawned = true;
                        _interiorPedStage = 0;
                        _dealerSpawned = _securitySpawned = _waitressSpawned = _patronSpawned = 0;
                        _dealerModel = _securityModel = _waitressModel = _patronModel = _patronModelF = 0;
                    }
                    return;
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.SpawnInteriorPeds", ex); }
        }

        /// <summary>
        /// Call every frame to advance exterior ped state machine (valet).
        /// </summary>
        public static void UpdateExteriorPeds()
        {
            if (_exteriorActivated && !_exteriorPedsSpawned)
            {
                SpawnExteriorPeds();
            }
        }

        /// <summary>
        /// Call every frame to advance interior ped state machine (dealers, security, waitresses).
        /// </summary>
        public static void UpdateInteriorPeds()
        {
            if (_interiorActivated && !_interiorPedsSpawned)
            {
                SpawnInteriorPeds();
            }
        }

        /// <summary>
        /// Call every frame to handle casino interior restrictions (no weapons, no wanted level, etc.)
        /// </summary>
        public static void UpdateCasinoInteriorRestrictions()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Check if player is inside casino interior
                float distToCasino = player.Position.DistanceTo(LuckyWheelCenter);
                if (distToCasino > 100f) return;

                // Disable weapon firing in casino
                Function.Call(Hash.SET_PLAYER_CAN_DO_DRIVE_BY, Game.Player, false);
                Function.Call(Hash.DISABLE_PLAYER_FIRING, Game.Player, true);

                // Clear any wanted level inside casino
                if (Function.Call<int>(Hash.GET_PLAYER_WANTED_LEVEL, Game.Player) > 0)
                {
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, Game.Player, 0, false);
                }

                // Disable melee/weapon switching
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.Attack, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.Attack2, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.MeleeAttack1, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.MeleeAttack2, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.SelectWeapon, true);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.UpdateCasinoInteriorRestrictions", ex); }
        }

        /// <summary>
        /// Handle drinking at the casino bar - like GTA Online
        /// </summary>
        public static void HandleDrinking()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Check if player is inside casino
                float distToCasino = player.Position.DistanceTo(LuckyWheelCenter);
                if (distToCasino > 100f) return;

                // Bar position (from decompiled scripts - casino bar area)
                Vector3 barPos = new Vector3(1115.0f, 235.0f, -50.6f);
                float distToBar = player.Position.DistanceTo(barPos);

                if (distToBar < 2.5f)
                {
                    ShowHelp("Press ~INPUT_CONTEXT~ to ~y~buy a drink~w~ ($50).");

                    if (CasinoWorld.ContextJustPressed())
                    {
                        if (Chips >= 50)
                        {
                            DeductChips(50);
                            StartDrinking(player);
                        }
                        else
                        {
                            GTA.UI.Screen.ShowSubtitle("~r~Not enough chips for a drink!~w~", 2000);
                        }
                    }
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.HandleDrinking", ex); }
        }

        private static int _drinkingPed = 0;
        private static int _drinkProp = 0;
        private static string _drinkAnimDict = "anim_heist@prison_heiststation@drinks";
        private static string _drinkAnim = "drink_loop";

        private static void StartDrinking(Ped player)
        {
            try
            {
                // Request anim dict
                RequestAnimDict(_drinkAnimDict);
                if (!AnimDictLoaded(_drinkAnimDict)) return;

                // Create drink prop (whiskey glass)
                int drinkModel = Joaat("prop_drink_whisky");
                if (!ModelLoaded(drinkModel))
                {
                    RequestModel(drinkModel);
                    return;
                }

                Vector3 drinkPos = player.Position + player.ForwardVector * 0.3f + Vector3.WorldUp * 0.6f;
                _drinkProp = CreateProp(drinkModel, drinkPos, false);
                ModelNoLongerNeeded(drinkModel);

                // Attach drink to player hand
                if (_drinkProp != 0)
                {
                    int boneIndex = Function.Call<int>(Hash.GET_PED_BONE_INDEX, player, 0x49D9); // Right hand bone
                    Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, _drinkProp, player, boneIndex, 0.02f, 0.0f, -0.02f, 0f, 0f, 0f, true, true, false, true, 2, true);
                }

                // Play drinking animation
                Function.Call(Hash.TASK_PLAY_ANIM, player, _drinkAnimDict, _drinkAnim, 8.0f, -8.0f, -1, 49, 0f, false, false, false);

                // Play drinking sound
                SoundFrontend("DRINK", "dlc_vw_casino_drinks_sounds");

                // Award small RP bonus
                CasinoWorld.Log("CasinoWorld: Player started drinking at bar");

                // Schedule drink finish after 5 seconds
                int finishTime = Game.GameTime + 5000;
                // Use a simple state check in UpdateCasinoInteriorRestrictions or a new method
                _drinkingPed = player.Handle;
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.StartDrinking", ex); }
        }

        /// <summary>
        /// Check and finish drinking animation
        /// </summary>
        public static void UpdateDrinking()
        {
            try
            {
                if (_drinkingPed == 0) return;

                Ped player = Game.Player.Character;
                if (player == null || !player.Exists() || player.Handle != _drinkingPed)
                {
                    CleanupDrinking();
                    return;
                }

                // Check if animation is done or player moved
                if (!Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, player, _drinkAnimDict, _drinkAnim, 3) ||
                    player.Position.DistanceTo(new Vector3(1115.0f, 235.0f, -50.6f)) > 3f)
                {
                    CleanupDrinking();
                }
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.UpdateDrinking", ex); }
        }

        private static void CleanupDrinking()
        {
            try
            {
                if (_drinkingPed != 0)
                {
                    // Use native directly with handle since Ped constructor doesn't take handle in SHVDN3
                    Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, _drinkingPed);
                }
                if (_drinkProp != 0)
                {
                    DeleteEntity(_drinkProp);
                    _drinkProp = 0;
                }
                _drinkingPed = 0;
                RemoveAnimDict(_drinkAnimDict);
            }
            catch { }
        }

        public static void ForcePlayerIntoGamingFloor(Ped player)
        {
            try
            {
                if (_interiorKey == 0) return;
                Function.Call(Hash.FORCE_ROOM_FOR_ENTITY, player, _interiorKey, _roomKey);
                ModLogger.Info($"CasinoWorld: Forced player into room {_roomKey} of interior {_interiorKey}");
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.ForcePlayerIntoGamingFloor", ex); }
        }

        // ==================== MODELS & PROPS ====================
        public static void RequestModel(int hash)
        {
            try { Function.Call(Hash.REQUEST_MODEL, hash); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.RequestModel", ex); }
        }

        public static bool ModelLoaded(int hash)
        {
            try { return Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash); }
            catch { return false; }
        }

        public static bool ModelValid(int hash)
        {
            try { return Function.Call<bool>(Hash.IS_MODEL_VALID, hash) && Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, hash); }
            catch { return false; }
        }

        public static void ModelNoLongerNeeded(int hash)
        {
            try { Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, hash); }
            catch { }
        }

        public static int CreateProp(int modelHash, Vector3 pos, bool collides)
        {
            try
            {
                int obj = Function.Call<int>(Hash.CREATE_OBJECT_NO_OFFSET, modelHash, pos.X, pos.Y, pos.Z, false, true, collides);
                if (obj != 0)
                {
                    Function.Call(Hash.FREEZE_ENTITY_POSITION, obj, true);
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, obj, true, true);
                }
                return obj;
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.CreateProp", ex); return 0; }
        }

        public static void DeleteEntity(int entity)
        {
            if (entity == 0) return;
            try
            {
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, false);
                Function.Call(Hash.DELETE_ENTITY, entity);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.DeleteEntity", ex); }
        }

        // ==================== Peds ====================
        public static int CreatePedAt(int modelHash, Vector3 pos, float heading)
        {
            try
            {
                int ped = Function.Call<int>(Hash.CREATE_PED, 4, modelHash, pos.X, pos.Y, pos.Z, heading, false, true);
                if (ped != 0)
                {
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
                    Function.Call(Hash.SET_ENTITY_INVINCIBLE, ped, true);
                    Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, 1);
                    Function.Call(Hash.SET_PED_SEEING_RANGE, ped, 25);
                }
                return ped;
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.CreatePedAt", ex); return 0; }
        }

        // ==================== Anim dictionaries ====================
        public static void RequestAnimDict(string dict)
        {
            try { Function.Call(Hash.REQUEST_ANIM_DICT, dict); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.RequestAnimDict", ex); }
        }

        public static bool AnimDictLoaded(string dict)
        {
            try { return Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict); }
            catch { return false; }
        }

        public static void RemoveAnimDict(string dict)
        {
            try { Function.Call(Hash.REMOVE_ANIM_DICT, dict); }
            catch { }
        }

        public static void PlayPedAnim(int pedHandle, string dict, string anim, float duration, bool keepTask)
        {
            if (pedHandle == 0) return;
            try
            {
                Function.Call(Hash.TASK_PLAY_ANIM, pedHandle, dict, anim, 4.0f, -4.0f, duration, (int)(keepTask ? 49 : 48), 0.0f, false, false);
                Function.Call(Hash.FORCE_PED_AI_AND_ANIMATION_UPDATE, pedHandle);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.PlayPedAnim", ex); }
        }

        public static void PlayEntityAnim(int entity, string dict, string anim, float duration)
        {
            try
            {
                // Decompiled order: (entity, anim, dict, duration, false, true, false, 0f, 2)
                Function.Call(Hash.PLAY_ENTITY_ANIM, entity, anim, dict, duration, false, true, false, 0f, 2);
                Function.Call(Hash.FORCE_ENTITY_AI_AND_ANIMATION_UPDATE, entity);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.PlayEntityAnim", ex); }
        }

        public static void StopEntityAnim(int entity, string dict, string anim)
        {
            try { Function.Call(Hash.STOP_ENTITY_ANIM, entity, anim, dict, 1.0f, false, false, true); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.StopEntityAnim", ex); }
        }

        public static bool AnimEventFired(Ped ped, string eventName)
        {
            try { return Function.Call<bool>(Hash.HAS_ANIM_EVENT_FIRED, ped, Joaat(eventName)); }
            catch { return false; }
        }

        public static void SetFacialOverride(string anim, string dict)
        {
            try { Function.Call(Hash.SET_FACIAL_IDLE_ANIM_OVERRIDE, Game.Player.Character, anim + "_Facial", dict); }
            catch { }
        }

        public static void ResetFacial()
        {
            try { Function.Call(Hash.RESET_FACIAL_IDLE_ANIM, Game.Player.Character); }
            catch { }
        }

        // ==================== Synchroized scenes ====================
        public static int CreateScene(Vector3 pos, Vector3 rot, int type, bool bob, bool shag, float scale, float radius, float angle)
        {
            try
            {
                return Function.Call<int>(Hash.NETWORK_CREATE_SYNCHRONISED_SCENE,
                    pos.X, pos.Y, pos.Z, rot.X, rot.Y, rot.Z, type, bob, shag, scale, radius, angle);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.CreateScene", ex); return 0; }
        }

        public static void AddPedToScene(int pedHandle, int scene, string dict, string anim, float duration, float transition, int flag1, int flag2, float radius, int stopDelay)
        {
            try { Function.Call(Hash.NETWORK_ADD_PED_TO_SYNCHRONISED_SCENE, pedHandle, scene, dict, anim, duration, transition, flag1, flag2, radius, stopDelay); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.AddPedToScene", ex); }
        }

        public static void AddMapEntityToScene(int scene, int modelHash, Vector3 pos, string dict, string anim, float duration, float transition, int flag)
        {
            try { Function.Call(Hash.NETWORK_ADD_MAP_ENTITY_TO_SYNCHRONISED_SCENE, scene, modelHash, pos.X, pos.Y, pos.Z, dict, anim, duration, transition, flag); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.AddMapEntityToScene", ex); }
        }

        public static void StartScene(int scene)
        {
            try { Function.Call(Hash.NETWORK_START_SYNCHRONISED_SCENE, scene); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.StartScene", ex); }
        }

        public static void StopScene(int scene)
        {
            try { Function.Call(Hash.NETWORK_STOP_SYNCHRONISED_SCENE, scene); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.StopScene", ex); }
        }

        public static float ScenePhase(int scene)
        {
            try { return Function.Call<float>(Hash.GET_SYNCHRONIZED_SCENE_PHASE, scene); }
            catch { return 0f; }
        }

        public static bool SceneRunning(int scene)
        {
            try { return Function.Call<bool>(Hash.IS_SYNCHRONIZED_SCENE_RUNNING, scene); }
            catch { return false; }
        }

        // ==================== Scaleforms ====================
        public static int RequestScaleform(string name)
        {
            try { return Function.Call<int>(Hash.REQUEST_SCALEFORM_MOVIE, name); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.RequestScaleform", ex); return 0; }
        }

        public static bool ScaleformFileExists(string name)
        {
            try { return Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_FILENAME_LOADED, name); }
            catch { return false; }
        }

        public static bool ScaleformLoaded(int handle)
        {
            try { return Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, handle); }
            catch { return false; }
        }

        public static void BeginMethod(int handle, string method)
        {
            try { Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, handle, method); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.BeginMethod", ex); }
        }

        public static void EndMethod()
        {
            try { Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD); }
            catch { }
        }

        public static void AddInt(int v) { try { Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, v); } catch { } }
        public static void AddFloat(float v) { try { Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_FLOAT, v); } catch { } }
        public static void AddBool(bool v) { try { Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_BOOL, v); } catch { } }
        public static void AddTextParam(string s) { try { Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_LITERAL_STRING, s); } catch { } }
        public static void AddTextureName(string s) { try { Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_TEXTURE_NAME_STRING, s); } catch { } }

        /// Push a formatted text token into a scaleform string slot (BEGIN/END_TEXT_COMMAND_SCALEFORM_STRING).
        public static void PushScaleformString(string s)
        {
            try
            {
                Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
                Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, s);
                Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.PushScaleformString", ex); }
        }

        public static void DrawScaleform(int handle, float x, float y, float w, float h)
        {
            try { Function.Call(Hash.DRAW_SCALEFORM_MOVIE, handle, x, y, w, h, 255, 255, 255, 255, 0); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.DrawScaleform", ex); }
        }

        public static void DrawScaleformFullscreen(int handle)
        {
            try { Function.Call(Hash.DRAW_SCALEFORM_MOVIE_FULLSCREEN, handle, 255, 255, 255, 255, 0); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.DrawScaleformFullscreen", ex); }
        }

        public static void SetLargeRT(int handle, bool on)
        {
            try { Function.Call(Hash.SET_SCALEFORM_MOVIE_TO_USE_LARGE_RT, handle, on); }
            catch { }
        }

        [HandleProcessCorruptedStateExceptions]
        public static void ScaleformNoLongerNeeded(int handle)
        {
            if (handle <= 0) return;
            try
            {
                // Use a safer approach - just call it and suppress any AccessViolationException
                // The native can crash if the handle was never valid or already freed
                Function.Call(Hash.SET_SCALEFORM_MOVIE_AS_NO_LONGER_NEEDED, handle);
            }
            catch (System.AccessViolationException)
            {
                // Native crash - ignore, the movie is already gone or handle was invalid
            }
            catch
            {
                // Other exceptions - ignore
            }
        }

        public static void SetSystemTimeScaleform(int handle, bool on)
        {
            try { Function.Call(Hash.SET_SCALEFORM_MOVIE_TO_USE_SYSTEM_TIME, handle, on); }
            catch { }
        }

        // ==================== Sounds ====================
        public static void SoundFrontend(string sample, string bank)
        {
            try { Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, sample, bank, true); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.SoundFrontend", ex); }
        }

        public static int NewSoundId()
        {
            try { return Function.Call<int>(Hash.GET_SOUND_ID); }
            catch { return -1; }
        }

        public static void PlaySoundFromCoord(int id, string sample, Vector3 pos, string bank)
        {
            try { Function.Call(Hash.PLAY_SOUND_FROM_COORD, id, sample, pos.X, pos.Y, pos.Z, bank, true, 0, false); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.PlaySoundFromCoord", ex); }
        }

        public static void PlaySoundFromPed(int id, string sample, Ped ped, string bank)
        {
            try { Function.Call(Hash.PLAY_SOUND_FROM_ENTITY, id, sample, ped, bank, true, 20); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.PlaySoundFromPed", ex); }
        }

        public static void SetSoundVar(int id, string var, float value)
        {
            try { Function.Call(Hash.SET_VARIABLE_ON_SOUND, id, var, value); }
            catch { }
        }

        public static bool SoundFinished(int id)
        {
            try { return Function.Call<bool>(Hash.HAS_SOUND_FINISHED, id); }
            catch { return true; }
        }

        public static void ReleaseSound(int id)
        {
            if (id < 0) return;
            try { Function.Call(Hash.RELEASE_SOUND_ID, id); }
            catch { }
        }

        // ==================== In-world prompts ====================
        public static void ShowHelp(string text)
        {
            try
            {
                Function.Call(Hash.DISPLAY_HELP_TEXT_THIS_FRAME, text, 3);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.ShowHelp", ex); }
        }

        public static void ShowFloatingHelp(string text, Vector3 world)
        {
            try
            {
                Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
                Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
                Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, 0f, 0f, 0);
                Function.Call(Hash.SET_FLOATING_HELP_TEXT_SCREEN_POSITION, 0.5f, 0.78f);
                Function.Call(Hash.SET_FLOATING_HELP_TEXT_STYLE, 0, 0, 255, 255, 1);
                Function.Call(Hash.SET_FLOATING_HELP_TEXT_WORLD_POSITION, world.X, world.Y, world.Z);
            }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.ShowFloatingHelp", ex); }
        }

        // ==================== Controls ====================
        public static bool ContextJustPressed()
        {
            try { return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, (int)Control.Context); }
            catch { return false; }
        }

        public static bool FrontendAcceptJustPressed()
        {
            try { return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)Control.FrontendAccept); }
            catch { return false; }
        }

        public static void DisableControl(Control c)
        {
            try { Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)c, true); }
            catch { }
        }

        public static void EnableControl(Control c)
        {
            try { Function.Call(Hash.ENABLE_CONTROL_ACTION, 0, (int)c, true); }
            catch { }
        }

        // ==================== Cameras / fades ====================
        public static void SetTableGamesCamera(int hash)
        {
            try { Function.Call(Hash.SET_TABLE_GAMES_CAMERA_THIS_UPDATE, hash); }
            catch (Exception ex) { ModLogger.Error("CasinoWorld.SetTableGamesCamera", ex); }
        }

        public static void FadeOut(int ms) { try { Function.Call(Hash.DO_SCREEN_FADE_OUT, ms, 0); } catch { } }
        public static void FadeIn(int ms) { try { Function.Call(Hash.DO_SCREEN_FADE_IN, ms, 0); } catch { } }
        public static bool FadedOut() { try { return Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT); } catch { return false; } }
        public static bool FadingOut() { try { return Function.Call<bool>(Hash.IS_SCREEN_FADING_OUT); } catch { return false; } }

        // ==================== Chip wallet (stub lacks GET/SET_PED_INNER_MONEY) ====================
        public static int Chips { get; private set; } = 1000;

        public static void DeductChips(int amount) { Chips -= amount; }
        public static void AwardChips(int amount) { Chips += amount; }

        public static void Log(string msg) => ModLogger.Info("CasinoWorld: " + msg);
    }
}
