using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;
using GTA.Math;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// Business Empire Module - All GTA Online businesses accessible in SP
    /// Nightclub, Arcade, Agency, Bunker, Hangar, Vehicle Warehouse, Auto Shop, etc.
    /// </summary>
    public sealed class BusinessEmpire
    {
        private static readonly Lazy<BusinessEmpire> _instance = new Lazy<BusinessEmpire>(() => new BusinessEmpire());
        public static BusinessEmpire Instance => _instance.Value;

        // Business Blips
        private readonly Dictionary<string, Blip> _businessBlips = new Dictionary<string, Blip>();

        // Business Data with integer sprite IDs
        private readonly BusinessData[] _businesses = new[]
        {
            // Nightclub - sprite 471
            new BusinessData("Nightclub", 471, new Vector3(-1605.0f, -301.0f, -78.0f), "ba_int_placement_ba_interior_0_dlc_int_01_ba_milo_", new Vector3(-1605.0f, -301.0f, -78.0f)),

            // Arcade - sprite 566
            new BusinessData("Arcade", 566, new Vector3(2330.0f, 2570.0f, 46.0f), "tr_tuner_shop_strawberry", new Vector3(2330.0f, 2570.0f, 46.0f)),

            // Agency (Fixer HQ) - sprite 531
            new BusinessData("Agency", 531, new Vector3(-1045.0f, -238.0f, 38.0f), "sf_fixeroffice_bh1_05", new Vector3(-1045.0f, -238.0f, 38.0f)),

            // Bunker (first one - Chumash) - sprite 498
            new BusinessData("Bunker", 498, new Vector3(848.6f, 2996.6f, 45.8f), "gr_case0_bunkerclosed", new Vector3(899.6f, -3246.0f, -98.1f)),

            // Hangar (LSIA) - sprite 431
            new BusinessData("Hangar", 431, new Vector3(-1650.0f, -3145.0f, 14.0f), "xm_x17dlc_int_placement", new Vector3(-1650.0f, -3145.0f, 14.0f)),

            // Vehicle Warehouse - sprite 524
            new BusinessData("Vehicle Warehouse", 524, new Vector3(994.6f, -3002.6f, -39.6f), "imp_impexp_interior_placement_interior_1_impexp_intwaremed_milo_", new Vector3(994.6f, -3002.6f, -39.6f)),

            // CEO Office - Maze Bank West - sprite 475
            new BusinessData("CEO Office", 475, new Vector3(-1392.7f, -480.5f, 72.0f), "ex_sm_15_office_02b", new Vector3(-1392.7f, -480.5f, 72.0f)),

            // MC Clubhouse - sprite 492
            new BusinessData("MC Clubhouse", 492, new Vector3(1107.0f, -3157.4f, -37.5f), "bkr_biker_interior_placement_interior_0_biker_dlc_int_01_milo", new Vector3(1107.0f, -3157.4f, -37.5f)),

            // Auto Shop - sprite 638
            new BusinessData("Auto Shop", 638, new Vector3(-585.8f, -282.7f, 35.5f), "tr_tuner_shop_mesa", new Vector3(-585.8f, -282.7f, 35.5f)),

            // Salvage Yard - sprite 668
            new BusinessData("Salvage Yard", 668, new Vector3(2331.3f, 2574.1f, 46.7f), "tr_tuner_shop_mission", new Vector3(2331.3f, 2574.1f, 46.7f)),
        };

        private int _lastInteractionTime = 0;
        private const int InteractionCooldown = 2000;

        private BusinessEmpire() { }

        public void Initialize()
        {
            try
            {
                // Business IPLs loaded on-demand when player enters a business
                // (Removed eager LoadBusinesses() to prevent black screen on startup)

                // Create blips for each business (markers removed: CREATE_MARKER missing in stub DLL)
                foreach (var biz in _businesses)
                {
                    CreateBusinessBlip(biz);
                }

                ModLogger.Info($"BusinessEmpire: Initialized {_businesses.Length} businesses (IPLs lazy-loaded)");
            }
            catch (Exception ex)
            {
                ModLogger.Error("BusinessEmpire.Initialize", ex);
            }
        }

        private void CreateBusinessBlip(BusinessData biz)
        {
            try
            {
                Blip blip = Blip.Create(biz.ExteriorPos);
                blip.Sprite = (BlipSprite)biz.BlipSprite;
                blip.Color = BlipColor.Green;
                blip.IsShortRange = true;
                blip.Scale = 0.8f;
                _businessBlips[biz.Name] = blip;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"BusinessEmpire.CreateBlip({biz.Name})", ex);
            }
        }

        public void Update()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Find the single nearest entry within range (multiple businesses share exterior positions)
                BusinessData nearest = null;
                float nearestDist = float.MaxValue;

                foreach (var biz in _businesses)
                {
                    float dist = player.Position.DistanceTo(biz.ExteriorPos);
                    if (dist < 15f && dist < nearestDist)
                    {
                        nearest = biz;
                        nearestDist = dist;
                    }
                }

                if (nearest != null)
                {
                    ShowHelpText($"Press ~INPUT_CONTEXT~ to enter ~g~{nearest.Name}~w~.");

                    if (IsControlJustPressed(Control.Context) && Game.GameTime - _lastInteractionTime > InteractionCooldown)
                    {
                        _lastInteractionTime = Game.GameTime;
                        EnterBusiness(player, nearest);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("BusinessEmpire.Update", ex);
            }
        }

        private void EnterBusiness(Ped player, BusinessData biz)
        {
            try
            {
                ModLogger.Info($"BusinessEmpire: Entering {biz.Name}...");

                Ped p = player;
                Vector3 target = biz.InteriorPos;
                string ipl = biz.IPL;
                FadeHelper.FadeOutAndTeleport(500, () =>
                {
                    // Load the business IPL on-demand
                    if (!IPLLoader.IsLoaded(ipl))
                        Function.Call(Hash.REQUEST_IPL, ipl);

                    p.Position = target;
                    p.Heading = 0f;

                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, p, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, p, 0, false);

                    Notification.PostTicker($"~g~Welcome to {biz.Name}!~w~", false);
                    ModLogger.Info($"BusinessEmpire: Entered {biz.Name}");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error($"BusinessEmpire.EnterBusiness({biz.Name})", ex);
            }
        }

        private bool IsControlJustPressed(Control control)
        {
            return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, (int)control);
        }

        private void ShowHelpText(string text)
        {
            try
            {
                Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
                Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
                Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, true, -1);
            }
            catch
            {
                GTA.UI.Screen.ShowSubtitle(text, 100);
            }
        }

        public void Shutdown()
        {
            foreach (var kvp in _businessBlips)
            {
                try
                {
                    if (kvp.Value != null && kvp.Value.Exists())
                        kvp.Value.Delete();
                }
                catch { }
            }
            _businessBlips.Clear();
            ModLogger.Info("BusinessEmpire: Shutdown complete");
        }

        private class BusinessData
        {
            public string Name { get; }
            public int BlipSprite { get; }
            public Vector3 ExteriorPos { get; }
            public string IPL { get; }
            public Vector3 InteriorPos { get; }

            public BusinessData(string name, int sprite, Vector3 exterior, string ipl, Vector3 interior)
            {
                Name = name;
                BlipSprite = sprite;
                ExteriorPos = exterior;
                IPL = ipl;
                InteriorPos = interior;
            }
        }
    }
}