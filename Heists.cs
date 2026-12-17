using System;
using GTA;
using GTA.Native;
using GTA.Math;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// Heists Module - Doomsday Heist, Casino Heist, Cayo Perico Heist setup
    /// </summary>
    public sealed class Heists
    {
        private static readonly Lazy<Heists> _instance = new Lazy<Heists>(() => new Heists());
        public static Heists Instance => _instance.Value;

        private Blip _facilityBlip;
        private Blip _cayoBlip;

        // Facility (Doomsday Heist)
        private static readonly Vector3 FacilityEntrance = new Vector3(481.0f, 2995.1f, 43.97f); // Oilfields Bunker
        private static readonly Vector3 FacilityInterior = new Vector3(1107.0f, -3157.4f, -37.5f); // Using clubhouse as placeholder

        // Cayo Perico
        private static readonly Vector3 CayoPericoEntrance = new Vector3(-1650.0f, -3145.0f, 14.0f); // Near LSIA
        private static readonly Vector3 CayoPericoInterior = new Vector3(4840.0f, -5174.0f, 2.0f); // Cayo Perico island

        private int _lastInteractionTime = 0;
        private const int InteractionCooldown = 2000;

        private Heists() { }

        public void Initialize()
        {
            try
            {
                // Heist IPLs loaded on-demand when player enters Facility or travels to Cayo Perico
                // (Removed eager LoadHeists() to prevent black screen on startup)

                // Facility Blip (markers removed: CREATE_MARKER missing in stub DLL)
                _facilityBlip = Blip.Create(FacilityEntrance);
                _facilityBlip.Sprite = (BlipSprite)498; // Facility blip sprite
                _facilityBlip.Color = BlipColor.Blue;
                _facilityBlip.IsShortRange = true;
                _facilityBlip.Scale = 0.8f;

                // Cayo Perico Blip
                _cayoBlip = Blip.Create(CayoPericoEntrance);
                _cayoBlip.Sprite = (BlipSprite)472; // Island blip sprite
                _cayoBlip.Color = BlipColor.Purple;
                _cayoBlip.IsShortRange = true;
                _cayoBlip.Scale = 1.0f;

                ModLogger.Info("Heists: Initialized - Facility and Cayo Perico access points created (IPLs lazy-loaded)");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Heists.Initialize", ex);
            }
        }

        public void Update()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Facility interaction
                float facilityDist = player.Position.DistanceTo(FacilityEntrance);
                if (facilityDist < 20f)
                {
                    ShowHelpText("Press ~INPUT_CONTEXT~ to enter ~b~Doomsday Facility~w~.");

                    if (IsControlJustPressed(Control.Context) && Game.GameTime - _lastInteractionTime > InteractionCooldown)
                    {
                        _lastInteractionTime = Game.GameTime;
                        EnterFacility(player);
                    }
                }

                // Cayo Perico interaction
                float cayoDist = player.Position.DistanceTo(CayoPericoEntrance);
                if (cayoDist < 30f)
                {
                    ShowHelpText("Press ~INPUT_CONTEXT~ to travel to ~p~Cayo Perico~w~.");

                    if (IsControlJustPressed(Control.Context) && Game.GameTime - _lastInteractionTime > InteractionCooldown)
                    {
                        _lastInteractionTime = Game.GameTime;
                        TravelToCayoPerico(player);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Heists.Update", ex);
            }
        }

        private void EnterFacility(Ped player)
        {
            try
            {
                ModLogger.Info("Heists: Entering Doomsday Facility...");

                Ped p = player;
                FadeHelper.FadeOutAndTeleport(500, () =>
                {
                    // Load Facility IPL on-demand
                    foreach (string ipl in IPLLoader.GetDoomsdayIPLs())
                    {
                        if (!IPLLoader.IsLoaded(ipl))
                            Function.Call(Hash.REQUEST_IPL, ipl);
                    }

                    p.Position = FacilityInterior;
                    p.Heading = 0f;
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, p, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, p, 0, false);

                    Notification.PostTicker("~b~Doomsday Heist Facility~w~ - Plan your heist!", false);
                    ModLogger.Info("Heists: Entered Facility");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error("Heists.EnterFacility", ex);
            }
        }

        private void TravelToCayoPerico(Ped player)
        {
            try
            {
                ModLogger.Info("Heists: Traveling to Cayo Perico...");

                Ped p = player;
                FadeHelper.FadeOutAndTeleport(1000, () =>
                {
                    // Teleport to Cayo Perico coordinates
                    p.Position = CayoPericoInterior;
                    p.Heading = 0f;
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, p, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, p, 0, false);

                    // Load Cayo Perico IPLs if not already loaded
                    foreach (string ipl in IPLLoader.GetCayoPericoIPLs())
                    {
                        if (!IPLLoader.IsLoaded(ipl))
                            Function.Call(Hash.REQUEST_IPL, ipl);
                    }

                    Notification.PostTicker("~p~Welcome to Cayo Perico!~w~ Scope out the island.", false);
                    ModLogger.Info("Heists: Arrived at Cayo Perico");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error("Heists.TravelToCayoPerico", ex);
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
            try
            {
                if (_facilityBlip != null && _facilityBlip.Exists()) _facilityBlip.Delete();
                if (_cayoBlip != null && _cayoBlip.Exists()) _cayoBlip.Delete();

                ModLogger.Info("Heists: Shutdown complete");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Heists.Shutdown", ex);
            }
        }
    }
}