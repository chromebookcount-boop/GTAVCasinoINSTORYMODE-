using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;
using GTA.Math;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// Properties Module - All GTA Online apartments, garages, and safehouses in SP
    /// </summary>
    public sealed class Properties
    {
        private static readonly Lazy<Properties> _instance = new Lazy<Properties>(() => new Properties());
        public static Properties Instance => _instance.Value;

        private readonly Dictionary<string, Blip> _propertyBlips = new Dictionary<string, Blip>();

        // All purchasable properties with exterior/interior coordinates
        // House blip sprite = 350, Garage = 357
        private readonly PropertyData[] _properties = new[]
        {
            // ============ HIGH-END APARTMENTS (Eclipse Towers, etc.) ============
            new PropertyData("Eclipse Towers 1", 350, new Vector3(-773.4f, 341.8f, 211.4f), "apa_v_mp_h_01_a", new Vector3(-786.9f, 315.8f, 217.6f)),
            new PropertyData("Eclipse Towers 2", 350, new Vector3(-773.4f, 341.8f, 211.4f), "apa_v_mp_h_02_a", new Vector3(-786.9f, 315.8f, 187.9f)),
            new PropertyData("Eclipse Towers 3", 350, new Vector3(-773.4f, 341.8f, 211.4f), "apa_v_mp_h_03_a", new Vector3(-774.0f, 342.2f, 196.7f)),

            // ============ DELL PERRO HEIGHTS ============
            new PropertyData("Del Perro Heights 4", 350, new Vector3(-1468.1f, -541.8f, 73.4f), "apa_v_mp_h_04_a", new Vector3(-787.1f, 315.7f, 217.6f)),
            new PropertyData("Del Perro Heights 7", 350, new Vector3(-1477.1f, -538.8f, 55.5f), "apa_v_mp_h_05_a", new Vector3(-787.0f, 315.7f, 187.9f)),

            // ============ RICHARD MAJESTIC ============
            new PropertyData("Richard Majestic 2", 350, new Vector3(-915.8f, -379.4f, 113.7f), "apa_v_mp_h_06_a", new Vector3(-774.0f, 342.1f, 196.7f)),

            // ============ TINSEL TOWERS ============
            new PropertyData("Tinsel Towers 42", 350, new Vector3(-614.9f, 40.7f, 97.6f), "apa_v_mp_h_07_a", new Vector3(-787.1f, 315.7f, 217.6f)),

            // ============ INTEGRITY WAY ============
            new PropertyData("Integrity Way 28", 350, new Vector3(-18.1f, -583.7f, 79.5f), "apa_v_mp_h_08_a", new Vector3(-786.9f, 315.6f, 217.6f)),
            new PropertyData("Integrity Way 30", 350, new Vector3(-35.3f, -580.4f, 88.7f), "apa_v_mp_h_01_b", new Vector3(-774.0f, 342.0f, 196.7f)),

            // ============ LOW-END APARTMENTS ============
            new PropertyData("South Rockford Dr", 350, new Vector3(261.5f, -998.8f, -99.0f), "apa_v_mp_h_01_c", new Vector3(-786.9f, 315.6f, 187.9f)),
            new PropertyData("Blvd Del Perro", 350, new Vector3(-1468.1f, -541.8f, 73.4f), "apa_v_mp_h_02_c", new Vector3(-786.8f, 315.6f, 187.9f)),

            // ============ GARAGES ============
            new PropertyData("2-Car Garage (Mirror Park)", 357, new Vector3(173.3f, -1003.6f, -99.7f), "gr_case0_bunkerclosed", new Vector3(173.3f, -1003.6f, -99.7f)),
            new PropertyData("6-Car Garage (Mirror Park)", 357, new Vector3(197.8f, -1002.3f, -99.7f), "gr_case0_bunkerclosed", new Vector3(197.8f, -1002.3f, -99.7f)),
            new PropertyData("10-Car Garage (Mirror Park)", 357, new Vector3(230.0f, -981.8f, -99.7f), "gr_case0_bunkerclosed", new Vector3(230.0f, -981.8f, -99.7f)),

            new PropertyData("2-Car Garage (Vespucci)", 357, new Vector3(-1148.0f, -2001.0f, 13.2f), "gr_case0_bunkerclosed", new Vector3(-1148.0f, -2001.0f, 13.2f)),
            new PropertyData("6-Car Garage (Vespucci)", 357, new Vector3(-1148.0f, -2001.0f, 13.2f), "gr_case0_bunkerclosed", new Vector3(-1148.0f, -2001.0f, 13.2f)),
            new PropertyData("10-Car Garage (Vespucci)", 357, new Vector3(-1148.0f, -2001.0f, 13.2f), "gr_case0_bunkerclosed", new Vector3(-1148.0f, -2001.0f, 13.2f)),

            // ============ STILT HOUSES ============
            new PropertyData("Stilt House 1", 350, new Vector3(-1020.5f, 663.3f, 153.5f), "DES_StiltHouse_imapend", new Vector3(-1020.5f, 663.3f, 153.5f)),
            new PropertyData("Stilt House 2", 350, new Vector3(-1020.5f, 663.3f, 153.5f), "DES_stilthouse_rebuild", new Vector3(-1020.5f, 663.3f, 153.5f)),

            // ============ SPECIAL PROPERTIES ============
            new PropertyData("Motel Room", 350, new Vector3(152.3f, -1004.5f, -99.0f), "TrevorsTrailerTidy", new Vector3(1975.6f, 3820.5f, 33.4f)),
            new PropertyData("Trevor's Trailer", 350, new Vector3(1975.6f, 3820.5f, 33.4f), "TrevorsTrailerTrash", new Vector3(1975.6f, 3820.5f, 33.4f)),
        };

        private int _lastInteractionTime = 0;
        private const int InteractionCooldown = 2000;

        private Properties() { }

        public void Initialize()
        {
            try
            {
                // Apartment IPLs loaded on-demand when player enters a property
                // (Removed eager LoadApartments() to prevent black screen on startup)

                // Create blips for each property (markers removed: CREATE_MARKER missing in stub DLL)
                foreach (var prop in _properties)
                {
                    CreatePropertyBlip(prop);
                }

                ModLogger.Info($"Properties: Initialized {_properties.Length} properties (IPLs lazy-loaded)");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Properties.Initialize", ex);
            }
        }

        private void CreatePropertyBlip(PropertyData prop)
        {
            try
            {
                Blip blip = Blip.Create(prop.ExteriorPos);
                blip.Sprite = (BlipSprite)prop.BlipSprite;
                blip.Color = BlipColor.White;
                blip.IsShortRange = true;
                blip.Scale = 0.7f;
                _propertyBlips[prop.Name] = blip;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Properties.CreateBlip({prop.Name})", ex);
            }
        }

        public void Update()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Find the single nearest entry within range (multiple properties share exterior positions)
                PropertyData nearest = null;
                float nearestDist = float.MaxValue;

                foreach (var prop in _properties)
                {
                    float dist = player.Position.DistanceTo(prop.ExteriorPos);
                    if (dist < 10f && dist < nearestDist)
                    {
                        nearest = prop;
                        nearestDist = dist;
                    }
                }

                if (nearest != null)
                {
                    ShowHelpText($"Press ~INPUT_CONTEXT~ to enter ~w~{nearest.Name}~w~.");

                    if (IsControlJustPressed(Control.Context) && Game.GameTime - _lastInteractionTime > InteractionCooldown)
                    {
                        _lastInteractionTime = Game.GameTime;
                        EnterProperty(player, nearest);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Properties.Update", ex);
            }
        }

        private void EnterProperty(Ped player, PropertyData prop)
        {
            try
            {
                ModLogger.Info($"Properties: Entering {prop.Name}...");

                Ped p = player;
                Vector3 target = prop.InteriorPos;
                string ipl = prop.IPL;
                FadeHelper.FadeOutAndTeleport(500, () =>
                {
                    // Ensure the IPL is loaded
                    Function.Call(Hash.REQUEST_IPL, ipl);

                    p.Position = target;
                    p.Heading = 0f;
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, p, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, p, 0, false);

                    Notification.PostTicker($"~w~Welcome to {prop.Name}!~w~", false);
                    ModLogger.Info($"Properties: Entered {prop.Name}");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Properties.EnterProperty({prop.Name})", ex);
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
            foreach (var kvp in _propertyBlips)
            {
                try
                {
                    if (kvp.Value != null && kvp.Value.Exists())
                        kvp.Value.Delete();
                }
                catch { }
            }
            _propertyBlips.Clear();
            ModLogger.Info("Properties: Shutdown complete");
        }

        private class PropertyData
        {
            public string Name { get; }
            public int BlipSprite { get; }
            public Vector3 ExteriorPos { get; }
            public string IPL { get; }
            public Vector3 InteriorPos { get; }

            public PropertyData(string name, int sprite, Vector3 exterior, string ipl, Vector3 interior)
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