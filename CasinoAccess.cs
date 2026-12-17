using System;
using GTA;
using GTA.Native;
using GTA.Math;
using GTA.UI;

namespace GTAMod
{
    /// <summary>
    /// Casino Access Module - Diamond Casino & Resort entrance, interior access, and games
    /// E-press entry like GTA Online, proper fade/teleport to interior
    /// </summary>
    public sealed class CasinoAccess
    {
        // ==================== CONSTANTS ====================
        private const float InteractionRange = 2.0f;
        private const int InteractionCooldown = 2000; // ms

        // Casino Exterior (Diamond Casino & Resort)
        private static readonly Vector3 CasinoEntrance = new Vector3(925.42f, 45.28f, 81.10f);
        private static readonly Vector3 CasinoEntranceHeading = new Vector3(0f, 0f, 70f);

        // Casino Interior Coordinates
        private static readonly Vector3 CasinoMainFloor = new Vector3(1100.0f, 220.0f, -50.0f);  // Main gaming floor

        // ==================== STATE ====================
        private Blip _casinoBlip;
        private bool _isInsideCasino = false;
        private Vector3 _exitPosition;
        private int _lastInteractionTime = 0;
        private bool _markersOn = true;

        // ==================== INITIALIZATION ====================
        public void Initialize()
        {
            try
            {
                // Load Casino IPLs
                IPLLoader.LoadCasino();

                // Activate casino exterior entity sets (valet, entrance, signage) immediately
                CasinoWorld.ActivateExterior();

                // Create Blip (Name assignment omitted: SET_BLIP_NAME missing in stub DLL)
                _casinoBlip = Blip.Create(CasinoEntrance);
                if (_casinoBlip != null)
                {
                    _casinoBlip.Sprite = (BlipSprite)617; // Casino blip sprite
                    _casinoBlip.Color = BlipColor.Yellow;
                    _casinoBlip.IsShortRange = true;
                    _casinoBlip.Scale = 0.9f;
                }

                ModLogger.Info("CasinoAccess: Initialized - Blip created at Diamond Casino, exterior activated");
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.Initialize", ex);
            }
        }

        // ==================== UPDATE LOOP ====================
        public void Update()
        {
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;

                // Handle casino entrance/exit interaction
                HandleEntranceInteraction(player);

                // Handle inside casino logic (forced exit via ESC)
                if (_isInsideCasino)
                {
                    HandleInsideCasino(player);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.Update", ex);
            }
        }

        // ==================== ENTRANCE HANDLING ====================
        private void HandleEntranceInteraction(Ped player)
        {
            float distToEntrance = player.Position.DistanceTo(CasinoEntrance);

            // Outside casino - show E prompt at entrance
            if (distToEntrance < 10f && !_isInsideCasino)
            {
                ShowHelpText("Press ~INPUT_CONTEXT~ to enter ~y~Diamond Casino & Resort~w~.");

                // E-key (Control.Context) to enter
                if (CasinoWorld.ContextJustPressed() && Game.GameTime - _lastInteractionTime > InteractionCooldown)
                {
                    _lastInteractionTime = Game.GameTime;
                    EnterCasino(player);
                }
            }
        }

        private void EnterCasino(Ped player)
        {
            try
            {
                ModLogger.Info("CasinoAccess: Entering casino via E-press...");

                // Save exit position (outside casino entrance)
                _exitPosition = CasinoEntrance;

                // Fade out, teleport once the fade completes, then fade back in
                Ped p = player;
                FadeHelper.FadeOutAndTeleport(500, () =>
                {
                    // Teleport to casino main floor
                    p.Position = CasinoMainFloor;
                    p.Heading = 0f;

                    // Clear any wanted level
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NO_DROP, p, 0, false);
                    Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, p, 0, false);

                    // Ensure interior is activated and force player into gaming floor room
                    CasinoWorld.EnsureCasinoFloor();
                    CasinoWorld.ForcePlayerIntoGamingFloor(p);

                    _isInsideCasino = true;

                    Notification.PostTicker("~g~Welcome to the Diamond Casino & Resort!~w~", false);
                    ModLogger.Info("CasinoAccess: Entered casino main floor via E-press");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.EnterCasino", ex);
            }
        }

        private void ExitCasino(Ped player)
        {
            // Forced exit via ESC - fade/teleport back to entrance
            try
            {
                ModLogger.Info("CasinoAccess: Forced exit casino via ESC");
                Ped p = player;
                Vector3 exit = _exitPosition;
                FadeHelper.FadeOutAndTeleport(500, () =>
                {
                    p.Position = exit;
                    p.Heading = 70f;

                    _isInsideCasino = false;

                    Notification.PostTicker("~y~Thanks for visiting!~w~", false);
                    ModLogger.Info("CasinoAccess: Forced exit complete");
                });
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.ExitCasino", ex);
            }
        }

        // ==================== INSIDE CASINO LOGIC ====================
        // Player can press ESC to force-exit if doors glitch
        private void HandleInsideCasino(Ped player)
        {
            if (IsControlJustPressed(Control.FrontendCancel) && Game.GameTime - _lastInteractionTime > InteractionCooldown)
            {
                _lastInteractionTime = Game.GameTime;
                ExitCasino(player);
            }
        }

        private void ShowHelpText(string text)
        {
            try
            {
                // Use native function to display help text
                Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
                Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
                Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, true, -1);
            }
            catch
            {
                // Fallback to notification
                GTA.UI.Screen.ShowSubtitle(text, 100);
            }
        }

        private bool IsControlJustPressed(Control control)
        {
            return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, (int)control);
        }

        // ==================== PUBLIC API ====================
        public void ToggleMarker()
        {
            try
            {
                if (_markersOn)
                {
                    // Turn markers off
                    if (_casinoBlip != null)
                    {
                        try
                        {
                            if (_casinoBlip.Exists())
                                _casinoBlip.Delete();
                        }
                        catch { }
                        _casinoBlip = null;
                    }
                    _markersOn = false;
                    ModLogger.Info("CasinoAccess: Marker and blip toggled OFF");
                    return;
                }

                // Turn markers back on
                _casinoBlip = Blip.Create(CasinoEntrance);
                if (_casinoBlip != null)
                {
                    try
                    {
                        _casinoBlip.Sprite = (BlipSprite)617; // Casino blip sprite
                        _casinoBlip.Color = BlipColor.Yellow;
                        _casinoBlip.IsShortRange = true;
                        _casinoBlip.Scale = 0.9f;
                    }
                    catch { _casinoBlip = null; }
                }

                _markersOn = true;
                ModLogger.Info("CasinoAccess: Marker and blip toggled ON");
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.ToggleMarker", ex);
            }
        }

        // ==================== CLEANUP ====================
        public void Shutdown()
        {
            try
            {
                if (_casinoBlip != null && _casinoBlip.Exists())
                {
                    _casinoBlip.Delete();
                    _casinoBlip = null;
                }
                _isInsideCasino = false;
                ModLogger.Info("CasinoAccess: Shutdown complete");
            }
            catch (Exception ex)
            {
                ModLogger.Error("CasinoAccess.Shutdown", ex);
            }
        }
    }
}