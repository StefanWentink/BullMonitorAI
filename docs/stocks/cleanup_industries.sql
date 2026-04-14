-- ════════════════════════════════════════════════════════════════════════════
-- BullMonitor — Industry & Sector Cleanup Script
-- Source data: docs/stocks/Duplicate_Industries.csv
--
-- WHAT THIS SCRIPT DOES
--   1. Cross-sector relocations  — stocks assigned to an industry in the
--      wrong sector are moved to the canonical industry in the right sector.
--   2. Within-sector merges      — over-specialised or duplicate industries
--      are collapsed into a broader parent industry.
--   3. Code & name normalisation — keeps industries with ugly generated codes
--      (triple underscores, sector-name prefix on domain names) are renamed.
--   4. Deactivate emptied rows   — industries drained of stocks are flagged
--      inactive; they are NOT deleted so FK history is preserved.
--   5. Deactivate spurious sectors — TRANSPORTATION / GENERAL / SERVICES
--      sectors that should never have been created as top-level sectors.
--
-- NOTE: Adjust table names if your EF migrations pluralised differently.
--       Run the sanity-check queries at the bottom BEFORE committing.
-- ════════════════════════════════════════════════════════════════════════════


  SELECT
  S.Code,
  I.*
  FROM [BullMonitor].[dbo].[Industries] I
  JOIN [BullMonitor].[dbo].[Sectors] S On S.Id = I.SectorId
  Order By I.SectorId
  
  SELECT
  S.Code,
  I.*
  FROM [BullMonitor].[dbo].[Industries] I
  JOIN [BullMonitor].[dbo].[Sectors] S On S.Id = I.SectorId
  Where I.[Description] like '%Aero%'
  Order By I.SectorId

  UPDATE Stocks SET IndustryId = 9 WHERE IndustryId in (601, 555);
  UPDATE Stocks SET IndustryId = 258 WHERE IndustryId in (571);
  UPDATE Stocks SET IndustryId = 11 WHERE IndustryId in (325);

  UPDATE Industries SET SectorId = 7 WHERE ID = 575;
  UPDATE Industries SET SectorId = 7 WHERE ID = 611;

  Delete from Sectors where Id not in (Select SectorId from Industries)
  Delete from Industries where Id not in (Select IndustryId from Stocks)

BEGIN TRANSACTION;


-- ════════════════════════════════════════════════════════════════════════════
-- SECTION 1 — CROSS-SECTOR RELOCATIONS
--
-- These are industries whose very existence in a sector makes no sense.
-- Example: FINANCIALS_BEVERAGES___WINERIES_AND_DISTILLERIES.
-- Each line shows [stock count] and the canonical destination.
-- ════════════════════════════════════════════════════════════════════════════


-- ── ENERGY sector: non-energy ghost industries ────────────────────────────

-- Marine shipping is not energy                                         [4]
UPDATE Stocks SET IndustryId = 9   WHERE IndustryId = 139;  -- → INDUSTRIALS / Transportation
-- Renewable power generation is a Utility                               [1]
UPDATE Stocks SET IndustryId = 31  WHERE IndustryId = 142;  -- → UTILITIES / Electric
-- Regulated water is a Utility                                          [1]
UPDATE Stocks SET IndustryId = 44  WHERE IndustryId = 308;  -- → UTILITIES / Unknown
-- Conglomerate mis-tagged as Energy                                     [1]
UPDATE Stocks SET IndustryId = 119 WHERE IndustryId = 512;  -- → INDUSTRIALS / Conglomerates


-- ── MATERIALS sector: non-materials ghost industries ─────────────────────

-- O&G Refining ended up in Materials                                    [2]
UPDATE Stocks SET IndustryId = 2   WHERE IndustryId = 345;  -- → ENERGY / Oil & Gas Refining
-- Medical R&D ended up in Materials                                     [1]
UPDATE Stocks SET IndustryId = 52  WHERE IndustryId = 368;  -- → HEALTHCARE / Medical Diagnostics
-- Packaged foods ended up in Materials                                  [1]
UPDATE Stocks SET IndustryId = 15  WHERE IndustryId = 379;  -- → CONSUMER_STAP / Food & Beverages
-- Diversified Utilities ended up in Materials                           [1]
UPDATE Stocks SET IndustryId = 31  WHERE IndustryId = 565;  -- → UTILITIES / Electric


-- ── INDUSTRIALS sector: non-industrial ghost industries ──────────────────

-- IT Services is Technology                                             [1]
UPDATE Stocks SET IndustryId = 27  WHERE IndustryId = 134;  -- → TECHNOLOGY / IT Services
-- O&G Equipment is Energy                                               [2]
UPDATE Stocks SET IndustryId = 3   WHERE IndustryId = 137;  -- → ENERGY / Oil & Gas Equipment
-- Paper & Forest Products belong in Materials                           [1]
UPDATE Stocks SET IndustryId = 116 WHERE IndustryId = 200;  -- → MATERIALS / Paper & Forest
-- Beverages are Consumer Staples, not Industrials                       [1]
UPDATE Stocks SET IndustryId = 15  WHERE IndustryId = 254;  -- → CONSUMER_STAP / Food & Beverages
-- Communication Equipment belongs in Technology                         [1]
UPDATE Stocks SET IndustryId = 79  WHERE IndustryId = 311;  -- → TECHNOLOGY / Comm. Equipment
-- Credit Services belong in Financials                                  [1]
UPDATE Stocks SET IndustryId = 24  WHERE IndustryId = 331;  -- → FINANCIALS / Capital Markets
-- Medical R&D belongs in Healthcare                                     [1]
UPDATE Stocks SET IndustryId = 52  WHERE IndustryId = 358;  -- → HEALTHCARE / Medical Diagnostics
-- Real Estate General belongs in Real Estate sector                     [1]
UPDATE Stocks SET IndustryId = 34  WHERE IndustryId = 366;  -- → REAL_ESTATE / RE Management
-- Auto Dealerships are Consumer Discretionary                           [1]
UPDATE Stocks SET IndustryId = 11  WHERE IndustryId = 423;  -- → CONSUMER_DISC / Automobiles
-- Software belongs in Technology                                        [1]
UPDATE Stocks SET IndustryId = 25  WHERE IndustryId = 527;  -- → TECHNOLOGY / Software


-- ── CONSUMER_DISC sector: non-consumer-disc ghost industries ─────────────

-- Media & Entertainment → Communication Services (GICS 2018 reclassification) [13]
UPDATE Stocks SET IndustryId = 30  WHERE IndustryId = 14;   -- → COMMUNICATION / Media & Entertainment
-- Agricultural Farm Products are Consumer Staples                       [17]
UPDATE Stocks SET IndustryId = 15  WHERE IndustryId = 58;   -- → CONSUMER_STAP / Food & Beverages
-- Industrial Machinery is Industrials                                   [2]
UPDATE Stocks SET IndustryId = 8   WHERE IndustryId = 127;  -- → INDUSTRIALS / Machinery
-- Consulting is a business service, not consumer                        [1]
UPDATE Stocks SET IndustryId = 55  WHERE IndustryId = 150;  -- → INDUSTRIALS / Business Services
-- Software belongs in Technology                                        [1]
UPDATE Stocks SET IndustryId = 25  WHERE IndustryId = 160;  -- → TECHNOLOGY / Software
-- O&G Refining ended up in Consumer Disc                                [1]
UPDATE Stocks SET IndustryId = 2   WHERE IndustryId = 299;  -- → ENERGY / Oil & Gas Refining
-- Electronic Gaming belongs in Communication Services                   [1]
UPDATE Stocks SET IndustryId = 258 WHERE IndustryId = 383;  -- → COMMUNICATION / Gaming
-- Internet Content belongs in Communication                             [1]
UPDATE Stocks SET IndustryId = 69  WHERE IndustryId = 433;  -- → COMMUNICATION / Internet Content
-- O&G Energy ended up in Consumer Disc                                  [1]
UPDATE Stocks SET IndustryId = 1   WHERE IndustryId = 436;  -- → ENERGY / Oil & Gas E&P
-- Shell Companies belong in Financials                                  [2]
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 414;  -- → FINANCIALS / Shell Companies


-- ── HEALTHCARE sector: non-healthcare ghost industries ───────────────────

-- Industrial Machinery ended up in Healthcare                           [1]
UPDATE Stocks SET IndustryId = 8   WHERE IndustryId = 144;  -- → INDUSTRIALS / Machinery
-- Financial Conglomerates ended up in Healthcare                        [2]
UPDATE Stocks SET IndustryId = 41  WHERE IndustryId = 241;  -- → FINANCIALS / Unknown
-- Health IT software is still Technology                                [2]
UPDATE Stocks SET IndustryId = 25  WHERE IndustryId IN (329, 472); -- → TECHNOLOGY / Software
-- Precious metals ended up in Healthcare                                [1]
UPDATE Stocks SET IndustryId = 5   WHERE IndustryId = 493;  -- → MATERIALS / Metals & Mining


-- ── FINANCIALS sector: non-financial ghost industries ────────────────────

-- Application software belongs in Technology                            [13]
UPDATE Stocks SET IndustryId = 25  WHERE IndustryId = 228;  -- → TECHNOLOGY / Software
-- Infrastructure software is Technology                                 [6]
UPDATE Stocks SET IndustryId = 27  WHERE IndustryId = 269;  -- → TECHNOLOGY / IT Services
-- Media & Entertainment belongs in Communication                        [11]
UPDATE Stocks SET IndustryId = 30  WHERE IndustryId = 281;  -- → COMMUNICATION / Media & Entertainment
-- Consulting is an Industrials business service                         [10]
UPDATE Stocks SET IndustryId = 55  WHERE IndustryId = 289;  -- → INDUSTRIALS / Business Services
-- Beverages — Wineries & Distilleries are Consumer Staples (the canonical egregious example) [5]
UPDATE Stocks SET IndustryId = 15  WHERE IndustryId = 373;  -- → CONSUMER_STAP / Food & Beverages
-- IT Services belong in Technology                                      [13]
UPDATE Stocks SET IndustryId = 27  WHERE IndustryId = 398;  -- → TECHNOLOGY / IT Services
-- Marine Shipping belongs in Transportation                             [12]
UPDATE Stocks SET IndustryId = 9   WHERE IndustryId = 448;  -- → INDUSTRIALS / Transportation
-- Medical Devices belong in Healthcare                                  [9]
UPDATE Stocks SET IndustryId = 20  WHERE IndustryId = 508;  -- → HEALTHCARE / Equipment & Supplies


-- ── TECHNOLOGY sector: non-technology ghost industries ───────────────────

-- Telecom Services belongs in Communication                             [3]
UPDATE Stocks SET IndustryId = 29  WHERE IndustryId = 57;   -- → COMMUNICATION / Telecom
-- Entertainment belongs in Communication                                [4]
UPDATE Stocks SET IndustryId = 30  WHERE IndustryId = 64;   -- → COMMUNICATION / Media & Entertainment
-- Capital Markets belong in Financials                                  [7]
UPDATE Stocks SET IndustryId = 24  WHERE IndustryId = 125;  -- → FINANCIALS / Capital Markets
-- Industrial Machinery ended up in Technology                           [2]
UPDATE Stocks SET IndustryId = 8   WHERE IndustryId = 247;  -- → INDUSTRIALS / Machinery
-- Internet Content belongs in Communication                             [10]
UPDATE Stocks SET IndustryId = 69  WHERE IndustryId = 264;  -- → COMMUNICATION / Internet Content
-- Solar power generation is a Utility                                   [4]
UPDATE Stocks SET IndustryId = 31  WHERE IndustryId = 270;  -- → UTILITIES / Electric
-- Staffing belongs in Industrials                                       [2]
UPDATE Stocks SET IndustryId = 87  WHERE IndustryId = 323;  -- → INDUSTRIALS / Staffing
-- Biotechnology belongs in Healthcare                                   [2]
UPDATE Stocks SET IndustryId = 19  WHERE IndustryId = 333;  -- → HEALTHCARE / Biotechnology
-- Pharmaceuticals belong in Healthcare                                  [1]
UPDATE Stocks SET IndustryId = 18  WHERE IndustryId = 336;  -- → HEALTHCARE / Pharmaceuticals
-- Precious metals ended up in Technology                                [1]
UPDATE Stocks SET IndustryId = 5   WHERE IndustryId = 338;  -- → MATERIALS / Metals & Mining
-- Real Estate development ended up in Technology                        [3]
UPDATE Stocks SET IndustryId = 34  WHERE IndustryId = 342;  -- → REAL_ESTATE / RE Management
-- Shell companies belong in Financials                                  [9]
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 356;  -- → FINANCIALS / Shell Companies
-- Education belongs in Consumer Disc                                    [2]
UPDATE Stocks SET IndustryId = 110 WHERE IndustryId = 387;  -- → CONSUMER_DISC / Education
-- Engineering & Construction belongs in Industrials                     [2]
UPDATE Stocks SET IndustryId = 10  WHERE IndustryId = 461;  -- → INDUSTRIALS / Construction & Engineering
-- Leisure / hospitality belongs in Consumer Disc                        [1]
UPDATE Stocks SET IndustryId = 13  WHERE IndustryId = 532;  -- → CONSUMER_DISC / Hotels, Restaurants & Leisure
-- Medical Devices belong in Healthcare                                  [1]
UPDATE Stocks SET IndustryId = 20  WHERE IndustryId = 547;  -- → HEALTHCARE / Equipment & Supplies


-- ── COMMUNICATION sector: non-communication ghost industries ─────────────

-- Auto Dealerships are Consumer Discretionary                           [1]
UPDATE Stocks SET IndustryId = 11  WHERE IndustryId = 105;  -- → CONSUMER_DISC / Automobiles
-- Staffing belongs in Industrials                                       [2]
UPDATE Stocks SET IndustryId = 87  WHERE IndustryId = 314;  -- → INDUSTRIALS / Staffing
-- Shell Companies belong in Financials                                  [1]
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 536;  -- → FINANCIALS / Shell Companies
-- Education belongs in Consumer Disc                                    [1]
UPDATE Stocks SET IndustryId = 110 WHERE IndustryId = 541;  -- → CONSUMER_DISC / Education


-- ── UTILITIES sector: non-utilities ghost industries ─────────────────────

-- Conglomerates ended up in Utilities                                   [3]
UPDATE Stocks SET IndustryId = 119 WHERE IndustryId = 211;  -- → INDUSTRIALS / Conglomerates
-- Infrastructure software is Technology                                 [4]
UPDATE Stocks SET IndustryId = 27  WHERE IndustryId = 272;  -- → TECHNOLOGY / IT Services
-- O&G Energy ended up in Utilities                                      [2]
UPDATE Stocks SET IndustryId = 1   WHERE IndustryId = 301;  -- → ENERGY / Oil & Gas E&P


-- ── REAL_ESTATE sector: non-real-estate ghost industries ─────────────────

-- PropTech software: sector intent was Real Estate, keep there          [15]
UPDATE Stocks SET IndustryId = 34  WHERE IndustryId = 121;  -- → REAL_ESTATE / RE Management
-- Tower REITs (AMT, CCI type): infrastructure but classified as RE      [2]
UPDATE Stocks SET IndustryId = 34  WHERE IndustryId = 180;  -- → REAL_ESTATE / RE Management
-- Conglomerates tagged to Real Estate                                   [5]
UPDATE Stocks SET IndustryId = 34  WHERE IndustryId = 186;  -- → REAL_ESTATE / RE Management
-- Pipeline MLPs mis-classified as Real Estate                           [8]
UPDATE Stocks SET IndustryId = 1   WHERE IndustryId = 266;  -- → ENERGY / Oil & Gas E&P
-- Financial Conglomerates ended up in Real Estate                       [2]
UPDATE Stocks SET IndustryId = 41  WHERE IndustryId = 375;  -- → FINANCIALS / Unknown
-- Shell Companies belong in Financials                                  [6]
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 418;  -- → FINANCIALS / Shell Companies


-- ── TRANSPORTATION sector (spurious — dissolve entirely into INDUSTRIALS) ─
-- This sector duplicates the INDUSTRIALS / Transportation industry (id=9).
-- All sub-industries map there.                                         [1 total]
UPDATE Stocks SET IndustryId = 9   WHERE IndustryId IN (47, 48, 49, 50, 51);


-- ── GENERAL sector (spurious — redistribute all stocks) ──────────────────
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 62;   -- Shell Companies   → FINANCIALS       [14]
UPDATE Stocks SET IndustryId = 12  WHERE IndustryId = 76;   -- Specialty Retail  → CONSUMER_DISC    [2]
UPDATE Stocks SET IndustryId = 24  WHERE IndustryId = 94;   -- Capital Markets   → FINANCIALS       [13]
UPDATE Stocks SET IndustryId = 9   WHERE IndustryId = 100;  -- Marine Shipping   → INDUSTRIALS      [1]
UPDATE Stocks SET IndustryId = 24  WHERE IndustryId = 185;  -- Fin. Conglomerates→ FINANCIALS       [7]
UPDATE Stocks SET IndustryId = 69  WHERE IndustryId = 370;  -- Internet Content  → COMMUNICATION    [1]
UPDATE Stocks SET IndustryId = 27  WHERE IndustryId = 390;  -- Software Infra    → TECHNOLOGY       [2]
UPDATE Stocks SET IndustryId = 5   WHERE IndustryId = 451;  -- Industrial Mats   → MATERIALS        [1]
UPDATE Stocks SET IndustryId = 21  WHERE IndustryId = 563;  -- Medical Care Fac  → HEALTHCARE       [1]


-- ── SERVICES sector (spurious — one industry) ────────────────────────────
UPDATE Stocks SET IndustryId = 24  WHERE IndustryId = 454;  -- Credit Services   → FINANCIALS       [1]


-- ── UNKNOWN sector — move specifically identifiable sub-industries ────────
-- (main UNKNOWN industry id=46 with 2127 stocks stays untouched)
UPDATE Stocks SET IndustryId = 12  WHERE IndustryId = 82;   -- Apparel Retail    → CONSUMER_DISC    [1]
UPDATE Stocks SET IndustryId = 20  WHERE IndustryId = 352;  -- Med. Instruments  → HEALTHCARE       [1]
UPDATE Stocks SET IndustryId = 41  WHERE IndustryId = 362;  -- Fin. Conglomerates→ FINANCIALS       [3]
UPDATE Stocks SET IndustryId = 25  WHERE IndustryId = 395;  -- Software          → TECHNOLOGY       [1]
UPDATE Stocks SET IndustryId = 78  WHERE IndustryId = 410;  -- Shell Companies   → FINANCIALS       [2]


-- ════════════════════════════════════════════════════════════════════════════
-- SECTION 2 — WITHIN-SECTOR MERGES
--
-- Industries that are correct sector but are either duplicates or too
-- granular to justify their own bucket.
-- ════════════════════════════════════════════════════════════════════════════

-- UTILITIES: "Regulated Gas" is just Gas Utilities with a different label [38]
UPDATE Stocks SET IndustryId = 32  WHERE IndustryId = 71;   -- → UTILITIES / Gas

-- COMMUNICATION: Broadcasting and Publishing are both forms of Media   [8 + 6]
UPDATE Stocks SET IndustryId = 30  WHERE IndustryId IN (146, 234); -- → Media & Entertainment

-- COMMUNICATION: Software - Services folds into Digital Platforms       [3]
-- (id=275 is renamed to COMMUNICATION_DIGITAL in Section 3 below)
UPDATE Stocks SET IndustryId = 275 WHERE IndustryId = 484;  -- → COMMUNICATION / Digital Platforms

-- CONSUMER_DISC: Three separate travel / hospitality buckets in one sector [23 + 9 + 12]
-- Gambling/Resorts, Travel Lodging, Travel Services → Hotels, Restaurants & Leisure
UPDATE Stocks SET IndustryId = 13  WHERE IndustryId IN (56, 112, 225);

-- CONSUMER_DISC: Luxury Goods is specialty retail                       [9]
UPDATE Stocks SET IndustryId = 12  WHERE IndustryId = 123;  -- → Specialty Retail

-- CONSUMER_DISC: Manufacturing - Textiles is consumer apparel           [1]
UPDATE Stocks SET IndustryId = 12  WHERE IndustryId = 205;  -- → Specialty Retail

-- CONSUMER_DISC → CONSUMER_STAP: Household & Personal Products          [21 + 9]
-- Personal care and household cleaning products are Consumer Staples
UPDATE Stocks SET IndustryId = 16  WHERE IndustryId IN (83, 109); -- → CONSUMER_STAP / Household

-- INDUSTRIALS: Metal Fabrication is industrial machinery                [25]
UPDATE Stocks SET IndustryId = 8   WHERE IndustryId = 67;   -- → Machinery

-- INDUSTRIALS: Consulting is a business service                         [11]
UPDATE Stocks SET IndustryId = 55  WHERE IndustryId = 75;   -- → Business Services

-- INDUSTRIALS: Integrated Freight & Logistics is transportation         [22]
UPDATE Stocks SET IndustryId = 9   WHERE IndustryId = 148;  -- → Transportation

-- MATERIALS: Chemicals - Specialty (0 stocks) merges into Chemicals
UPDATE Stocks SET IndustryId = 4   WHERE IndustryId = 73;   -- → Chemicals


-- ════════════════════════════════════════════════════════════════════════════
-- SECTION 3 — CODE & NAME NORMALISATION
--
-- Industries that are staying but have generated codes with triple
-- underscores, redundant sector-name prefixes, or inconsistent styles.
-- Format: SECTOR_SHORTNAME, max two levels, no triple underscores.
-- ════════════════════════════════════════════════════════════════════════════

-- ── MATERIALS ────────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'MATERIALS_PAPER_FOREST',
       Name        = 'Paper & Forest Products',
       Description = 'Paper, pulp, lumber, packaging, and forest product companies'
WHERE  Id = 116;  -- was: MATERIALS_PAPER_LUMBER_AND_FOREST_PRODUCTS

-- ── INDUSTRIALS ──────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'INDUSTRIALS_BIZ_SERVICES',
       Name        = 'Business Services',
       Description = 'Consulting, outsourcing, and business process service companies'
WHERE  Id = 55;   -- was: INDUSTRIALS_SPECIALTY_BUSINESS_SERVICES

UPDATE Industries
SET    Code        = 'INDUSTRIALS_SECURITY',
       Name        = 'Security & Protection',
       Description = 'Physical security, monitoring, and protective equipment companies'
WHERE  Id = 59;   -- was: INDUSTRIALS_SECURITY_AND_PROTECTION_SERVICES

UPDATE Industries
SET    Code        = 'INDUSTRIALS_RENTAL',
       Name        = 'Rental & Leasing',
       Description = 'Equipment, vehicle, and asset rental and leasing companies'
WHERE  Id = 60;   -- was: INDUSTRIALS_RENTAL_AND_LEASING_SERVICES

UPDATE Industries
SET    Code        = 'INDUSTRIALS_ELECTRICAL',
       Name        = 'Electrical Equipment',
       Description = 'Electrical components, switchgear, and industrial electrical equipment'
WHERE  Id = 65;   -- was: INDUSTRIALS_ELECTRICAL_EQUIPMENT_AND_PARTS

UPDATE Industries
SET    Code        = 'INDUSTRIALS_STAFFING',
       Name        = 'Staffing & Employment',
       Description = 'Temporary staffing, permanent placement, and workforce solutions'
WHERE  Id = 87;   -- was: INDUSTRIALS_STAFFING_AND_EMPLOYMENT_SERVICES

UPDATE Industries
SET    Code        = 'INDUSTRIALS_WASTE',
       Name        = 'Waste Management',
       Description = 'Waste collection, recycling, and environmental remediation services'
WHERE  Id = 114;  -- was: INDUSTRIALS_WASTE_MANAGEMENT

UPDATE Industries
SET    Code        = 'INDUSTRIALS_CONGLOM',
       Name        = 'Conglomerates',
       Description = 'Diversified industrials holding companies with multiple operating segments'
WHERE  Id = 119;  -- was: INDUSTRIALS_CONGLOMERATES

-- ── CONSUMER_DISC ─────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'CONSUMER_DISC_FURNISHINGS',
       Name        = 'Furnishings & Appliances',
       Description = 'Home furnishings, furniture, fixtures, and household appliances'
WHERE  Id = 61;   -- was: CONSUMER_DISC_FURNISHINGS_FIXTURES_AND_APPLIANCES

UPDATE Industries
SET    Code        = 'CONSUMER_DISC_PACKAGING',
       Name        = 'Packaging & Containers',
       Description = 'Consumer and industrial packaging, bottles, and container companies'
WHERE  Id = 63;   -- was: CONSUMER_DISC_PACKAGING_AND_CONTAINERS

UPDATE Industries
SET    Code        = 'CONSUMER_DISC_BIZ_EQUIP',
       Name        = 'Business Equipment & Supplies',
       Description = 'Office equipment, stationery, business supplies, and related products'
WHERE  Id = 74;   -- was: CONSUMER_DISC_BUSINESS_EQUIPMENT_AND_SUPPLIES

UPDATE Industries
SET    Code        = 'CONSUMER_DISC_FOOD',
       Name        = 'Packaged Foods',
       Description = 'Branded and packaged food, snack, and confectionery manufacturers'
WHERE  Id = 85;   -- was: CONSUMER_DISC_PACKAGED_FOODS

UPDATE Industries
SET    Code        = 'CONSUMER_DISC_HOMEBUILDERS',
       Name        = 'Residential Construction',
       Description = 'Homebuilders and residential real estate developers'
WHERE  Id = 102;  -- was: CONSUMER_DISC_RESIDENTIAL_CONSTRUCTION

UPDATE Industries
SET    Code        = 'CONSUMER_DISC_EDUCATION',
       Name        = 'Education Services',
       Description = 'Post-secondary education, online learning, and professional training'
WHERE  Id = 110;  -- was: CONSUMER_DISC_EDUCATION_AND_TRAINING_SERVICES

-- ── HEALTHCARE ────────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'HEALTHCARE_DIAGNOSTICS',
       Name        = 'Medical Diagnostics & Research',
       Description = 'Diagnostic testing, clinical research, and life science tools'
WHERE  Id = 52;   -- was: HEALTHCARE_MEDICAL___DIAGNOSTICS_AND_RESEARCH

-- ── FINANCIALS ────────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'FINANCIALS_ASSET_MGMT',
       Name        = 'Asset Management',
       Description = 'Investment managers, fund companies, and wealth management firms'
WHERE  Id = 54;   -- was: FINANCIALS_ASSET_MANAGEMENT

UPDATE Industries
SET    Code        = 'FINANCIALS_SHELL',
       Name        = 'Shell Companies',
       Description = 'Blank-check companies, SPACs, and shell holding vehicles'
WHERE  Id = 78;   -- was: FINANCIALS_SHELL_COMPANIES

-- ── TECHNOLOGY ────────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'TECHNOLOGY_COMM_EQUIP',
       Name        = 'Communication Equipment',
       Description = 'Networking hardware, routers, switches, and telecom equipment'
WHERE  Id = 79;   -- was: TECHNOLOGY_COMMUNICATION_EQUIPMENT

-- ── COMMUNICATION ─────────────────────────────────────────────────────────
UPDATE Industries
SET    Code        = 'COMMUNICATION_INTERNET',
       Name        = 'Internet Content & Information',
       Description = 'Online content platforms, search engines, and web portals'
WHERE  Id = 69;   -- was: COMMUNICATION_INTERNET_CONTENT_AND_INFORMATION

UPDATE Industries
SET    Code        = 'COMMUNICATION_ADVERTISING',
       Name        = 'Advertising Agencies',
       Description = 'Full-service advertising, digital marketing, and media buying agencies'
WHERE  Id = 107;  -- was: COMMUNICATION_ADVERTISING_AGENCIES

UPDATE Industries
SET    Code        = 'COMMUNICATION_GAMING',
       Name        = 'Electronic Gaming & Multimedia',
       Description = 'Video games, esports, interactive entertainment, and multimedia'
WHERE  Id = 258;  -- was: COMMUNICATION_ELECTRONIC_GAMING_AND_MULTIMEDIA

-- id=275 absorbed id=484 (Software - Services) in Section 2 above
UPDATE Industries
SET    Code        = 'COMMUNICATION_DIGITAL',
       Name        = 'Digital Platforms & Software',
       Description = 'Social media, digital communication platforms, and related software'
WHERE  Id = 275;  -- was: COMMUNICATION_SOFTWARE___APPLICATION


-- ════════════════════════════════════════════════════════════════════════════
-- SECTION 4 — DEACTIVATE EMPTIED INDUSTRIES
--
-- Every industry drained by Sections 1 & 2 is deactivated here.
-- IsActive = 0 rather than DELETE to preserve FK integrity.
-- ════════════════════════════════════════════════════════════════════════════

UPDATE Industries SET IsActive = 0 WHERE Id IN (
    -- ENERGY — wrong-sector ghost industries
    139,  -- ENERGY_MARINE_SHIPPING
    142,  -- ENERGY_RENEWABLE_UTILITIES
    308,  -- ENERGY_REGULATED_WATER
    512,  -- ENERGY_CONGLOMERATES

    -- MATERIALS — wrong-sector ghosts + specialty-chemicals merge
     73,  -- SPECIALTY (Chemicals - Specialty → CHEMICALS)
    345,  -- MATERIALS_OIL_AND_GAS_REFINING_AND_MARKETING
    368,  -- MATERIALS_MEDICAL___DIAGNOSTICS_AND_RESEARCH
    379,  -- MATERIALS_PACKAGED_FOODS
    407,  -- MATERIALS_OIL_AND_GAS_EXPLORATION_AND_PRODUCTION
    565,  -- MATERIALS_DIVERSIFIED_UTILITIES

    -- INDUSTRIALS — wrong-sector ghosts + within-sector merges
     67,  -- INDUSTRIALS_MANUFACTURING___METAL_FABRICATION (→ MACHINERY)
     75,  -- INDUSTRIALS_CONSULTING_SERVICES (→ BIZ_SERVICES)
     90,  -- INDUSTRIALS_ADVERTISING_AGENCIES
    134,  -- INDUSTRIALS_INFORMATION_TECHNOLOGY_SERVICES
    137,  -- INDUSTRIALS_OIL_AND_GAS_EQUIPMENT_AND_SERVICES
    148,  -- INDUSTRIALS_INTEGRATED_FREIGHT_AND_LOGISTICS (→ TRANSPORTATION)
    200,  -- INDUSTRIALS_PAPER_LUMBER_AND_FOREST_PRODUCTS
    254,  -- INDUSTRIALS_BEVERAGES___WINERIES_AND_DISTILLERIES
    311,  -- INDUSTRIALS_COMMUNICATION_EQUIPMENT
    331,  -- INDUSTRIALS_FINANCIAL___CREDIT_SERVICES
    358,  -- INDUSTRIALS_MEDICAL___DIAGNOSTICS_AND_RESEARCH
    366,  -- INDUSTRIALS_REAL_ESTATE___GENERAL
    423,  -- INDUSTRIALS_AUTO___DEALERSHIPS
    515,  -- INDUSTRIALS_COMPUTER_HARDWARE
    527,  -- INDUSTRIALS_SOFTWARE___APPLICATION

    -- CONSUMER_DISC — wrong-sector ghosts + within-sector merges
     14,  -- MEDIA (→ COMMUNICATION / Media & Entertainment)
     56,  -- CONSUMER_DISC_GAMBLING_RESORTS_AND_CASINOS (→ HOTELS_REST)
     58,  -- CONSUMER_DISC_AGRICULTURAL_FARM_PRODUCTS
     83,  -- CONSUMER_DISC_PERSONAL_PRODUCTS_AND_SERVICES (→ CONSUMER_STAP)
    109,  -- CONSUMER_DISC_HOUSEHOLD_AND_PERSONAL_PRODUCTS (→ CONSUMER_STAP)
    112,  -- CONSUMER_DISC_TRAVEL_LODGING (→ HOTELS_REST)
    123,  -- CONSUMER_DISC_LUXURY_GOODS (→ RETAIL)
    127,  -- CONSUMER_DISC_INDUSTRIAL___MACHINERY
    150,  -- CONSUMER_DISC_CONSULTING_SERVICES
    160,  -- CONSUMER_DISC_SOFTWARE___APPLICATION
    205,  -- CONSUMER_DISC_MANUFACTURING___TEXTILES (→ RETAIL)
    225,  -- CONSUMER_DISC_TRAVEL_SERVICES (→ HOTELS_REST)
    299,  -- CONSUMER_DISC_OIL_AND_GAS_REFINING_AND_MARKETING
    319,  -- CONSUMER_DISC_ADVERTISING_AGENCIES
    383,  -- CONSUMER_DISC_ELECTRONIC_GAMING_AND_MULTIMEDIA
    408,  -- CONSUMER_DISC_BIOTECHNOLOGY
    414,  -- CONSUMER_DISC_SHELL_COMPANIES
    433,  -- CONSUMER_DISC_INTERNET_CONTENT_AND_INFORMATION
    436,  -- CONSUMER_DISC_OIL_AND_GAS_ENERGY
    491,  -- CONSUMER_DISC_ASSET_MANAGEMENT

    -- HEALTHCARE — wrong-sector ghosts
    144,  -- HEALTHCARE_INDUSTRIAL___MACHINERY
    241,  -- HEALTHCARE_FINANCIAL___CONGLOMERATES
    329,  -- HEALTHCARE_SOFTWARE___INFRASTRUCTURE
    472,  -- HEALTHCARE_SOFTWARE___APPLICATION
    493,  -- HEALTHCARE_OTHER_PRECIOUS_METALS

    -- FINANCIALS — wrong-sector ghosts
    182,  -- FINANCIALS_COMPUTER_HARDWARE
    228,  -- FINANCIALS_SOFTWARE___APPLICATION
    269,  -- FINANCIALS_SOFTWARE___INFRASTRUCTURE
    281,  -- FINANCIALS_MEDIA_AND_ENTERTAINMENT
    289,  -- FINANCIALS_CONSULTING_SERVICES
    339,  -- FINANCIALS_BIOTECHNOLOGY
    373,  -- FINANCIALS_BEVERAGES___WINERIES_AND_DISTILLERIES
    398,  -- FINANCIALS_INFORMATION_TECHNOLOGY_SERVICES
    448,  -- FINANCIALS_MARINE_SHIPPING
    508,  -- FINANCIALS_MEDICAL___DEVICES
    555,  -- FINANCIALS_AIRLINES_AIRPORTS_AND_AIR_SERVICES

    -- TECHNOLOGY — wrong-sector ghosts
     57,  -- TECHNOLOGY_TELECOMMUNICATIONS_SERVICES
     64,  -- TECHNOLOGY_ENTERTAINMENT
    125,  -- TECHNOLOGY_FINANCIAL___CAPITAL_MARKETS
    198,  -- TECHNOLOGY_CONSUMER_ELECTRONICS
    218,  -- TECHNOLOGY_ADVERTISING_AGENCIES
    239,  -- TECHNOLOGY_ASSET_MANAGEMENT
    247,  -- TECHNOLOGY_INDUSTRIAL___MACHINERY
    264,  -- TECHNOLOGY_INTERNET_CONTENT_AND_INFORMATION
    270,  -- TECHNOLOGY_SOLAR
    323,  -- TECHNOLOGY_STAFFING_AND_EMPLOYMENT_SERVICES
    325,  -- TECHNOLOGY_AUTO___PARTS
    333,  -- TECHNOLOGY_BIOTECHNOLOGY
    336,  -- TECHNOLOGY_MEDICAL___PHARMACEUTICALS
    338,  -- TECHNOLOGY_OTHER_PRECIOUS_METALS
    342,  -- TECHNOLOGY_REAL_ESTATE___DEVELOPMENT
    354,  -- TECHNOLOGY_AEROSPACE_AND_DEFENSE
    356,  -- TECHNOLOGY_SHELL_COMPANIES
    387,  -- TECHNOLOGY_EDUCATION_AND_TRAINING_SERVICES
    446,  -- TECHNOLOGY_BUSINESS_EQUIPMENT_AND_SUPPLIES
    455,  -- TECHNOLOGY_FINANCIAL___CONGLOMERATES
    461,  -- TECHNOLOGY_ENGINEERING_AND_CONSTRUCTION
    532,  -- TECHNOLOGY_LEISURE
    547,  -- TECHNOLOGY_MEDICAL___DEVICES
    561,  -- TECHNOLOGY_ELECTRONIC_GAMING_AND_MULTIMEDIA

    -- COMMUNICATION — wrong-sector ghosts + within-sector merges
    105,  -- COMMUNICATION_AUTO___DEALERSHIPS
    146,  -- COMMUNICATION_BROADCASTING (→ MEDIA_ENT)
    234,  -- COMMUNICATION_PUBLISHING (→ MEDIA_ENT)
    314,  -- COMMUNICATION_STAFFING_AND_EMPLOYMENT_SERVICES
    484,  -- COMMUNICATION_SOFTWARE___SERVICES (→ COMMUNICATION_DIGITAL)
    536,  -- COMMUNICATION_SHELL_COMPANIES
    541,  -- COMMUNICATION_EDUCATION_AND_TRAINING_SERVICES

    -- UTILITIES — wrong-sector ghosts + gas merge
     71,  -- UTILITIES_REGULATED_GAS (→ GAS)
    211,  -- UTILITIES_CONGLOMERATES
    272,  -- UTILITIES_SOFTWARE___INFRASTRUCTURE
    301,  -- UTILITIES_OIL_AND_GAS_ENERGY

    -- REAL_ESTATE — wrong-sector ghosts
    121,  -- REAL_ESTATE_SOFTWARE___APPLICATION
    180,  -- REAL_ESTATE_TELECOMMUNICATIONS_SERVICES
    186,  -- REAL_ESTATE_CONGLOMERATES
    261,  -- REAL_ESTATE_AEROSPACE_AND_DEFENSE
    266,  -- REAL_ESTATE_OIL_AND_GAS_MIDSTREAM
    375,  -- REAL_ESTATE_FINANCIAL___CONGLOMERATES
    418,  -- REAL_ESTATE_SHELL_COMPANIES

    -- TRANSPORTATION sector industries (entire spurious sector dissolved)
     47,  -- TRANSPORTATION_SHIPPING
     48,  -- TRANSPORTATION_AIRFREIGHT
     49,  -- TRANSPORTATION_RAIL
     50,  -- TRANSPORTATION_SERVICES
     51,  -- TRANSPORTATION_AIRLINE

    -- GENERAL sector industries (entire spurious sector dissolved)
     62,  -- GENERAL_SHELL_COMPANIES
     76,  -- GENERAL_SPECIALTY_RETAIL
     94,  -- GENERAL_FINANCIAL___CAPITAL_MARKETS
    100,  -- GENERAL_MARINE_SHIPPING
    152,  -- GENERAL_ASSET_MANAGEMENT
    157,  -- GENERAL_ELECTRICAL_EQUIPMENT_AND_PARTS
    185,  -- GENERAL_FINANCIAL___CONGLOMERATES
    207,  -- GENERAL_BIOTECHNOLOGY
    370,  -- GENERAL_INTERNET_CONTENT_AND_INFORMATION
    390,  -- GENERAL_SOFTWARE___INFRASTRUCTURE
    451,  -- GENERAL_INDUSTRIAL_MATERIALS
    476,  -- GENERAL_BANKS___REGIONAL
    520,  -- GENERAL_AEROSPACE_AND_DEFENSE
    563,  -- GENERAL_MEDICAL___CARE_FACILITIES

    -- SERVICES sector (entire spurious sector dissolved)
    454,  -- SERVICES_FINANCIAL___CREDIT_SERVICES

    -- UNKNOWN sector sub-industries that were resolved
     82,  -- UNKNOWN_APPAREL___RETAIL
    172,  -- UNKNOWN_ASSET_MANAGEMENT___INCOME
    352,  -- UNKNOWN_MEDICAL___INSTRUMENTS_AND_SUPPLIES
    362,  -- UNKNOWN_FINANCIAL___CONGLOMERATES
    395,  -- UNKNOWN_SOFTWARE___APPLICATION
    410   -- UNKNOWN_SHELL_COMPANIES
);


-- ════════════════════════════════════════════════════════════════════════════
-- SECTION 5 — DEACTIVATE SPURIOUS SECTORS
--
-- TRANSPORTATION, GENERAL, and SERVICES were auto-created as top-level
-- sectors. All their industries are now empty and deactivated above.
-- ════════════════════════════════════════════════════════════════════════════

UPDATE Sectors SET IsActive = 0 WHERE Code IN ('TRANSPORTATION', 'GENERAL', 'SERVICES');


-- ════════════════════════════════════════════════════════════════════════════
-- SANITY CHECKS — run these as SELECT before COMMIT, expect 0 rows each
-- ════════════════════════════════════════════════════════════════════════════

-- 1. No active stock should still point at a deactivated industry
--    SELECT s.Id, s.Symbol, i.Code
--    FROM   Stocks s
--    JOIN   Industries i ON i.Id = s.IndustryId
--    WHERE  i.IsActive = 0;

-- 2. No active industry should still have a triple-underscore in its code
--    SELECT Id, Code, Name
--    FROM   Industries
--    WHERE  Code LIKE '%___%' AND IsActive = 1;

-- 3. No active industry should have a sector-name prefix that doesn't match
--    its actual sector (quick visual scan)
--    SELECT i.Code, i.Name, s.Code AS SectorCode
--    FROM   Industries i
--    JOIN   Sectors s ON s.Id = i.SectorId
--    WHERE  i.IsActive = 1
--    ORDER  BY s.Code, i.DisplayOrder;

-- 4. Stock distribution by canonical industry after the cleanup
--    SELECT s.Code AS Sector, i.Code AS Industry, i.Name, COUNT(*) AS Stocks
--    FROM   Stocks st
--    JOIN   Industries i ON i.Id = st.IndustryId
--    JOIN   Sectors s    ON s.Id  = i.SectorId
--    GROUP  BY s.Code, i.Code, i.Name
--    ORDER  BY s.Code, Stocks DESC;

-- ════════════════════════════════════════════════════════════════════════════

COMMIT;
