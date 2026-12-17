using System;
using System.Collections.Generic;
using System.Linq;
using GTA;
using GTA.Native;
using GTA.Math;

namespace GTAMod
{
    /// <summary>
    /// Comprehensive IPL Loader for GTA Online interiors in Single Player
    /// Loads all IPLs from: Casino, Businesses, Heists, Apartments, Offices, Bunkers, Facilities, Cayo Perico, North Yankton, etc.
    /// </summary>
    public static class IPLLoader
    {
        // ==================== CASINO IPLS ====================
        // Full casino IPL set from GTA Online (exterior + interior) - verified for build 3725
        private static readonly string[] CasinoIPLs = new[]
        {
            // Exterior - these replace the SP casino with MP version
            "vw_casino_main",
            "vw_casino_garage",
            "vw_casino_carpark",
            "vw_casino_penthouse",
            "hei_dlc_windows_casino",
            "hei_dlc_casino_aircon",
            "vw_dlc_casino_door",
            "hei_dlc_casino_door",
            // Billboards / signage
            "vw_casino_billboard",
            "vw_casino_billboard_lod",
            "vw_casino_carpark_lod",
            "vw_casino_garage_lod",
            "vw_casino_main_lod",
            "vw_casino_penthouse_lod",
            // Interior
            "hei_dlc_casino_inside",
            // Valet / ped paths / exterior props
            "vw_casino_valet",
            // Additional exterior props that might be needed
            "hei_dlc_casino_entrance",
            "vw_casino_banner"
        };

        // ==================== NIGHTCLUB IPLS ====================
        private static readonly string[] NightclubIPLs = new[]
        {
            "ba_int_placement_ba_interior_0_dlc_int_01_ba_milo_",
            "hei_sm_16_interior_v_bahama_milo_"
        };

        // ==================== ARENA WAR IPLS ====================
        private static readonly string[] ArenaWarIPLs = new[]
        {
            "xs_arena_interior",
            "xs_arena_interior_mod",
            "xs_arena_interior_mod_2",
            "xs_arena_interior_vip",
            "xs_int_placement_xs"
        };

        // ==================== APARTMENT IPLS (8 Styles) ====================
        private static readonly string[] ApartmentIPLs = new[]
        {
            // Modern
            "apa_v_mp_h_01_a", "apa_v_mp_h_01_c", "apa_v_mp_h_01_b",
            // Mody
            "apa_v_mp_h_02_a", "apa_v_mp_h_02_c", "apa_v_mp_h_02_b",
            // Vibrant
            "apa_v_mp_h_03_a", "apa_v_mp_h_03_c", "apa_v_mp_h_03_b",
            // Sharp
            "apa_v_mp_h_04_a", "apa_v_mp_h_04_c", "apa_v_mp_h_04_b",
            // Monochrome
            "apa_v_mp_h_05_a", "apa_v_mp_h_05_c", "apa_v_mp_h_05_b",
            // Seductive
            "apa_v_mp_h_06_a", "apa_v_mp_h_06_c", "apa_v_mp_h_06_b",
            // Regal
            "apa_v_mp_h_07_a", "apa_v_mp_h_07_c", "apa_v_mp_h_07_b",
            // Aqua
            "apa_v_mp_h_08_a", "apa_v_mp_h_08_c", "apa_v_mp_h_08_b"
        };

        // ==================== CEO OFFICE IPLS ====================
        private static readonly string[] OfficeIPLs = new[]
        {
            // Arcadius
            "ex_dt1_02_office_01a", "ex_dt1_02_office_01b", "ex_dt1_02_office_01c",
            "ex_dt1_02_office_02a", "ex_dt1_02_office_02b", "ex_dt1_02_office_02c",
            "ex_dt1_02_office_03a", "ex_dt1_02_office_03b", "ex_dt1_02_office_03c",
            // Maze Bank
            "ex_dt1_11_office_01a", "ex_dt1_11_office_01b", "ex_dt1_11_office_01c",
            "ex_dt1_11_office_02a", "ex_dt1_11_office_02b", "ex_dt1_11_office_02c",
            "ex_dt1_11_office_03a", "ex_dt1_11_office_03b", "ex_dt1_11_office_03c",
            // Lom Bank
            "ex_sm_13_office_01a", "ex_sm_13_office_01b", "ex_sm_13_office_01c",
            "ex_sm_13_office_02a", "ex_sm_13_office_02b", "ex_sm_13_office_02c",
            "ex_sm_13_office_03a", "ex_sm_13_office_03b", "ex_sm_13_office_03c",
            // Maze Bank West
            "ex_sm_15_office_01a", "ex_sm_15_office_01b", "ex_sm_15_office_01c",
            "ex_sm_15_office_02a", "ex_sm_15_office_02b", "ex_sm_15_office_02c",
            "ex_sm_15_office_03a", "ex_sm_15_office_03b", "ex_sm_15_office_03c"
        };

        // ==================== BIKER BUSINESS IPLS ====================
        private static readonly string[] BikerIPLs = new[]
        {
            // Clubhouses
            "bkr_biker_interior_placement_interior_0_biker_dlc_int_01_milo",
            "bkr_biker_interior_placement_interior_1_biker_dlc_int_02_milo",
            // Warehouses 1-5
            "bkr_biker_interior_placement_interior_2_biker_dlc_int_ware01_milo",
            "bkr_biker_interior_placement_interior_3_biker_dlc_int_ware02_milo",
            "bkr_biker_interior_placement_interior_4_biker_dlc_int_ware03_milo",
            "bkr_biker_interior_placement_interior_5_biker_dlc_int_ware04_milo",
            "bkr_biker_interior_placement_interior_6_biker_dlc_int_ware05_milo"
        };

        // ==================== CEO WAREHOUSE IPLS ====================
        private static readonly string[] WarehouseIPLs = new[]
        {
            // Small, Medium, Large
            "ex_exec_warehouse_placement_interior_0_int_warehouse_s_dlc_milo",
            "ex_exec_warehouse_placement_interior_1_int_warehouse_m_dlc_milo",
            "ex_exec_warehouse_placement_interior_2_int_warehouse_l_dlc_milo"
        };

        // ==================== VEHICLE WAREHOUSE IPLS ====================
        private static readonly string[] VehicleWarehouseIPLs = new[]
        {
            "imp_impexp_interior_placement_interior_1_impexp_intwaremed_milo_"
        };

        // ==================== BUNKER IPLS ====================
        private static readonly string[] BunkerIPLs = new[]
        {
            "gr_case0_bunkerclosed",    // Desert
            "gr_case1_bunkerclosed",    // Smoke Tree
            "gr_case2_bunkerclosed",    // Scrapyard
            "gr_case3_bunkerclosed",    // Oilfields
            "gr_case4_bunkerclosed",    // Raton Canyon
            "gr_case5_bunkerclosed",    // Grapeseed
            "gr_case6_bunkerclosed",    // Farmhouse
            "gr_case7_bunkerclosed",    // Paleto
            "gr_case9_bunkerclosed",    // Route 68
            "gr_case10_bunkerclosed",   // Zancudo
            "gr_case11_bunkerclosed"    // Route 1
        };

        // ==================== HANGAR IPLS ====================
        private static readonly string[] HangarIPLs = new[]
        {
            "xm_x17dlc_int_placement",
            "xm_siloentranceclosed_x17"
        };

        // ==================== TUNERS / AUTO SHOP IPLS ====================
        private static readonly string[] TunersIPLs = new[]
        {
            "tr_tuner_shop_strawberry",
            "tr_tuner_shop_burton",
            "tr_tuner_shop_mesa",
            "tr_tuner_shop_mission",
            "tr_tuner_shop_rancho"
        };

        // ==================== FIXER / AGENCY IPLS ====================
        private static readonly string[] AgencyIPLs = new[]
        {
            "sf_fixeroffice_bh1_05"
        };

        // ==================== DOOMSDAY HEIST IPLS ====================
        private static readonly string[] DoomsdayIPLs = new[]
        {
            "hei_carrier",
            "hei_Carrier_int1",
            "hei_yacht_heist",
            "hei_yacht_heist_Bridge",
            "FINBANK",
            "des_finale_vault",
            "post_hiest_unload",
            "refit_unload"
        };

        public static string[] GetDoomsdayIPLs() => DoomsdayIPLs;

        // ==================== CAYO PERICO IPLS ====================
        // ==================== CAYO PERICO IPLS ====================
        public static readonly string[] CayoPericoIPLs = new[]
        {
            "h4_islandx",
            "h4_islandairstrip",
            "h4_islandx_mansion",
            "h4_IslandX_Mansion_Vault",
            "h4_islandx_Mansion_Office",
            "h4_islandx_maindock",
            "h4_islandxdock",
            "h4_islandxtower",
            "h4_beach",
            "h4_islandx_checkpoint",
            "h4_islandx_barrack_props",
            "h4_islandx_sea_mines"
        };

        public static string[] GetCayoPericoIPLs() => CayoPericoIPLs;

        // ==================== NORTH YANKTON IPLS ====================
        private static readonly string[] NorthYanktonIPLs = new[]
        {
            "prologue01", "prologue02", "prologue03", "prologue04", "prologue05", "prologue06",
            "prologue_occl", "prologuerd"
        };

        // ==================== STORY/EXTRA IPLS ====================
        private static readonly string[] ExtraIPLs = new[]
        {
            "shr_int",
            "FIBlobby",
            "facelobby",
            "Coroner_Int_on",
            "RC12B_Default",
            "CS1_02_cf_onmission1",
            "sp1_10_real_interior",
            "Carwash_with_spinners",
            "v_tunnel_hole",
            "TrevorsTrailerTidy",
            "TrevorsTrailerTrash",
            "ch1_02_open",
            "bh1_47_joshhse_unburnt",
            "methtrailer_grp1",
            "id2_14_during1",
            "cargoship",
            "sunkcargoship",
            "SUNK_SHIP_FIRE",
            "redCarpet",
            "DES_StiltHouse_imapend",
            "DES_stilthouse_rebuild"
        };

        // Combined list of ALL IPLs
        public static readonly IReadOnlyList<string> AllIPLs = new List<string>()
            .Concat(CasinoIPLs)
            .Concat(NightclubIPLs)
            .Concat(ArenaWarIPLs)
            .Concat(ApartmentIPLs)
            .Concat(OfficeIPLs)
            .Concat(BikerIPLs)
            .Concat(WarehouseIPLs)
            .Concat(VehicleWarehouseIPLs)
            .Concat(BunkerIPLs)
            .Concat(HangarIPLs)
            .Concat(TunersIPLs)
            .Concat(AgencyIPLs)
            .Concat(DoomsdayIPLs)
            .Concat(CayoPericoIPLs)
            .Concat(NorthYanktonIPLs)
            .Concat(ExtraIPLs)
            .ToList();

        private static readonly HashSet<string> _loadedIPLs = new HashSet<string>();

        /// <summary>
        /// Loads all online IPLs into Single Player
        /// </summary>
        public static void LoadAll()
        {
            ModLogger.Info($"IPLLoader: Loading {AllIPLs.Count} IPLs...");
            int loaded = 0, failed = 0;

            foreach (string ipl in AllIPLs)
            {
                try
                {
                    Function.Call(Hash.REQUEST_IPL, ipl);
                    _loadedIPLs.Add(ipl);
                    loaded++;
                }
                catch (Exception ex)
                {
                    ModLogger.Error($"IPLLoader.LoadAll({ipl})", ex);
                    failed++;
                }
            }

            ModLogger.Info($"IPLLoader: Loaded {loaded} IPLs, {failed} failed");
        }

        /// <summary>
        /// Loads only Casino IPLs
        /// </summary>
        public static void LoadCasino()
        {
            ModLogger.Info("IPLLoader: Loading Casino IPLs...");
            foreach (string ipl in CasinoIPLs)
            {
                try
                {
                    Function.Call(Hash.REQUEST_IPL, ipl);
                    _loadedIPLs.Add(ipl);
                }
                catch (Exception ex)
                {
                    ModLogger.Error($"IPLLoader.LoadCasino({ipl})", ex);
                }
            }
        }

        /// <summary>
        /// Loads only Business IPLs (Nightclub, Arcade, Agency, Bunker, Hangar, etc.)
        /// </summary>
        public static void LoadBusinesses()
        {
            ModLogger.Info("IPLLoader: Loading Business IPLs...");
            foreach (string ipl in NightclubIPLs) LoadIPL(ipl);
            foreach (string ipl in ArenaWarIPLs) LoadIPL(ipl);
            foreach (string ipl in OfficeIPLs) LoadIPL(ipl);
            foreach (string ipl in BikerIPLs) LoadIPL(ipl);
            foreach (string ipl in WarehouseIPLs) LoadIPL(ipl);
            foreach (string ipl in VehicleWarehouseIPLs) LoadIPL(ipl);
            foreach (string ipl in BunkerIPLs) LoadIPL(ipl);
            foreach (string ipl in HangarIPLs) LoadIPL(ipl);
            foreach (string ipl in TunersIPLs) LoadIPL(ipl);
            foreach (string ipl in AgencyIPLs) LoadIPL(ipl);
        }

        /// <summary>
        /// Loads only Heist IPLs (Doomsday, Casino Heist, Cayo Perico)
        /// </summary>
        public static void LoadHeists()
        {
            ModLogger.Info("IPLLoader: Loading Heist IPLs...");
            foreach (string ipl in DoomsdayIPLs) LoadIPL(ipl);
            foreach (string ipl in CayoPericoIPLs) LoadIPL(ipl);
            // Casino heist uses CasinoIPLs
        }

        /// <summary>
        /// Loads only Apartment IPLs
        /// </summary>
        public static void LoadApartments()
        {
            ModLogger.Info("IPLLoader: Loading Apartment IPLs...");
            foreach (string ipl in ApartmentIPLs) LoadIPL(ipl);
        }

        /// <summary>
        /// Loads a single IPL
        /// </summary>
        private static void LoadIPL(string ipl)
        {
            try
            {
                Function.Call(Hash.REQUEST_IPL, ipl);
                _loadedIPLs.Add(ipl);
            }
            catch (Exception ex)
            {
                ModLogger.Error($"IPLLoader.LoadIPL({ipl})", ex);
            }
        }

        /// <summary>
        /// Unloads all loaded IPLs (call on script abort)
        /// </summary>
        public static void UnloadAll()
        {
            ModLogger.Info($"IPLLoader: Unloading {_loadedIPLs.Count} IPLs...");
            foreach (string ipl in _loadedIPLs)
            {
                try
                {
                    Function.Call(Hash.REMOVE_IPL, ipl);
                }
                catch (Exception ex)
                {
                    ModLogger.Error($"IPLLoader.UnloadAll({ipl})", ex);
                }
            }
            _loadedIPLs.Clear();
        }

        /// <summary>
        /// Checks if an IPL is currently loaded
        /// </summary>
        public static bool IsLoaded(string ipl)
        {
            return _loadedIPLs.Contains(ipl);
        }
    }
}