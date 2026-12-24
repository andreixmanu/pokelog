/* ============================================================
   PokéLog — Live Save Demo & Interactive UI
   Pure vanilla JavaScript · Zero build step · Zero dependencies
   ============================================================ */

(() => {
  "use strict";

  const SPRITE_BASE =
    "https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon";

  /* Type RGB map for soft radial sprite pools (12%–18% opacity) */
  const TYPE_RGB = {
    electric: "250, 204, 21",
    fire: "251, 113, 133",
    water: "56, 189, 248",
    grass: "52, 211, 153",
    psychic: "192, 132, 252",
    dragon: "129, 140, 248",
    normal: "161, 161, 170",
    ghost: "167, 139, 250",
    dark: "148, 163, 184",
    steel: "156, 163, 175",
    fairy: "244, 114, 182",
    ground: "217, 160, 102",
    fighting: "249, 115, 22",
    flying: "147, 197, 253",
    ice: "103, 232, 249",
  };

  /* Semantic category metadata */
  const CATEGORY_META = {
    pokedex: { label: "Pokédex", color: "var(--cat-pokedex)" },
    badges: { label: "Badges", color: "var(--cat-badges)" },
    battle: { label: "Battle", color: "var(--cat-battle)" },
    side: { label: "Side", color: "var(--cat-side)" },
  };

  /* ------------------------------------------------------------
     Inline SVG Cartridge Silhouettes (ds, gba, switch)
     Tinted via currentColor (--game-accent when active, #646E7E idle)
     ------------------------------------------------------------ */
  function getCartridgeSvg(kind, size = 26) {
    switch (kind) {
      case "ds":
        /* DS cartridge: square with bottom-right diagonal notch */
        return `
          <svg viewBox="0 0 28 28" width="${size}" height="${size}" fill="none" aria-hidden="true">
            <path d="M5 4.5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2V20l-4.5 5.5H7a2 2 0 0 1-2-2v-19Z"
              stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" fill="currentColor" fill-opacity="0.1"/>
            <rect x="8.5" y="6.5" width="11" height="11" rx="1"
              stroke="currentColor" stroke-width="1.2" stroke-opacity="0.7" fill="currentColor" fill-opacity="0.08"/>
            <path d="M12.5 21.5h3" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-opacity="0.6"/>
          </svg>`;
      case "gba":
        /* GBA cartridge: wide landscape with top lip */
        return `
          <svg viewBox="0 0 28 28" width="${size}" height="${size}" fill="none" aria-hidden="true">
            <path d="M2.5 9.5A1.5 1.5 0 0 1 4 8h20a1.5 1.5 0 0 1 1.5 1.5V20a1.5 1.5 0 0 1-1.5 1.5H4A1.5 1.5 0 0 1 2.5 20V9.5Z"
              stroke="currentColor" stroke-width="1.6" fill="currentColor" fill-opacity="0.1"/>
            <path d="M2.5 10.5h23" stroke="currentColor" stroke-width="1.2" stroke-opacity="0.6"/>
            <rect x="6.5" y="12.5" width="15" height="6" rx="0.8"
              stroke="currentColor" stroke-width="1.1" stroke-opacity="0.7" fill="currentColor" fill-opacity="0.08"/>
            <path d="M5 6.8h18" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-opacity="0.45"/>
          </svg>`;
      case "switch":
        /* Switch cartridge: narrow vertical with bottom pins */
        return `
          <svg viewBox="0 0 28 28" width="${size}" height="${size}" fill="none" aria-hidden="true">
            <path d="M7.5 4.5A1.5 1.5 0 0 1 9 3h10a1.5 1.5 0 0 1 1.5 1.5V23.5A1.5 1.5 0 0 1 19 25H9a1.5 1.5 0 0 1-1.5-1.5V4.5Z"
              stroke="currentColor" stroke-width="1.6" fill="currentColor" fill-opacity="0.1"/>
            <rect x="9.8" y="6.2" width="8.4" height="12.2" rx="0.8"
              stroke="currentColor" stroke-width="1.15" stroke-opacity="0.75" fill="currentColor" fill-opacity="0.08"/>
            <path d="M10.5 22v2.2M13 22v2.2M15.5 22v2.2M18 22v2.2"
              stroke="currentColor" stroke-width="1.2" stroke-linecap="round" stroke-opacity="0.55"/>
          </svg>`;
      default:
        return "";
    }
  }

  /* Category 14px icons */
  function getCategoryIcon(key, className = "kpi-icon") {
    switch (key) {
      case "pokedex":
        return `<svg class="${className}" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.4" aria-hidden="true">
          <circle cx="8" cy="8" r="6"/>
          <path d="M2 8h4m4 0h4"/>
          <circle cx="8" cy="8" r="2"/>
        </svg>`;
      case "badges":
        return `<svg class="${className}" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round" aria-hidden="true">
          <path d="M8 1.8 13 4.2v4.1c0 3-2.2 5.2-5 6-2.8-.8-5-3-5-6V4.2L8 1.8Z"/>
          <path d="M8 5.2l.85 1.7 1.9.28-1.37 1.33.32 1.88L8 9.5l-1.7.9.32-1.88L5.25 7.2l1.9-.28L8 5.2Z" fill="currentColor" stroke="none"/>
        </svg>`;
      case "battle":
        return `<svg class="${className}" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <path d="M12.8 2.8 6.5 9.1M4.5 7.5l4 4M3.2 12.8l2-2"/>
          <path d="M12.8 2.8h-2.6v2.6"/>
        </svg>`;
      case "side":
      default:
        return `<svg class="${className}" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <path d="M8 2.2 9.4 6l3.8 1.4L9.4 8.8 8 12.6 6.6 8.8 2.8 7.4 6.6 6 8 2.2Z"/>
        </svg>`;
    }
  }

  function getPokeballMini() {
    return `<svg class="pokeball-mini" viewBox="0 0 12 12" fill="none" aria-hidden="true">
      <circle cx="6" cy="6" r="5" fill="#1E2330" stroke="rgba(243,245,249,0.55)" stroke-width="1"/>
      <path d="M1.2 6a4.8 4.8 0 0 1 9.6 0H1.2Z" fill="#EF4444" fill-opacity="0.88"/>
      <line x1="1" y1="6" x2="11" y2="6" stroke="#0B0D13" stroke-width="1.2"/>
      <circle cx="6" cy="6" r="1.5" fill="#F3F5F9" stroke="#0B0D13" stroke-width="0.9"/>
    </svg>`;
  }

  function getShinySparkle() {
    return `<svg class="shiny-sparkle" viewBox="0 0 16 16" fill="currentColor" aria-label="Shiny" title="Shiny">
      <path d="M8 1.5 9.3 5.7 13.5 7 9.3 8.3 8 12.5 6.7 8.3 2.5 7 6.7 5.7 8 1.5Z"/>
      <circle cx="12.6" cy="12" r="1.1"/>
    </svg>`;
  }

  function getStarIcon(earned) {
    return `<svg class="star-icon${earned ? " is-earned" : ""}" viewBox="0 0 16 16" fill="currentColor" aria-hidden="true">
      <path d="M8 1.6l1.92 3.9 4.3.62-3.11 3.03.73 4.29L8 11.42l-3.84 2.02.73-4.29-3.11-3.03 4.3-.62L8 1.6Z"/>
    </svg>`;
  }

  /* Distinct geometric badge silhouettes per slot index */
  function getBadgeSvg(index, earned, color, name) {
    const shapes = [
      `<path d="M8 1.8 13 6l-5 8.2L3 6l5-4.2Z" fill="currentColor"/>`,
      `<circle cx="8" cy="8" r="5.6" fill="currentColor"/><circle cx="8" cy="8" r="2.2" fill="#0B0D13" fill-opacity="0.45"/>`,
      `<rect x="3" y="3" width="10" height="10" rx="2" transform="rotate(45 8 8)" fill="currentColor"/>`,
      `<path d="M8 2 13.5 5.2v5.6L8 14l-5.5-3.2V5.2L8 2Z" fill="currentColor"/>`,
      `<path d="M8 2.2c3 1.4 4.8 4 4.8 6.8a4.8 4.8 0 0 1-9.6 0c0-2.8 1.8-5.4 4.8-6.8Z" fill="currentColor"/>`,
      `<path d="M8 1.8 10 6h4l-3.2 2.4 1.2 4.2L8 10.2 4 12.6l1.2-4.2L2 6h4l2-4.2Z" fill="currentColor"/>`,
      `<rect x="2.6" y="4.2" width="10.8" height="7.6" rx="1.6" fill="currentColor"/>`,
      `<path d="M8 1.8 13 4.5v3.8c0 3-2.1 5.1-5 5.9-2.9-.8-5-2.9-5-5.9V4.5L8 1.8Z" fill="currentColor"/>`,
    ];
    const shape = shapes[index % shapes.length];
    return `<span class="badge-pip${earned ? " is-earned" : ""}" style="--badge-color: ${color}" title="${name}${earned ? " — Earned" : " — Unearned"}" aria-label="${name}${earned ? " earned" : " unearned"}">
      <svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true">${shape}</svg>
    </span>`;
  }

  /* ------------------------------------------------------------
     4 Demo Save Files
     ------------------------------------------------------------ */
  const DEMO_SAVES = [
    {
      id: "heartgold",
      title: "HeartGold",
      file: "HEARTGOLD.sav",
      cartridge: "ds",
      accent: "#F5B041",
      accentRgb: "245, 176, 65",
      glow: "rgba(245, 176, 65, 0.09)",
      trainer: {
        name: "ETHAN",
        id: "#55252",
        time: "18:48",
        money: "₽82,943",
      },
      badges: [
        { name: "Zephyr Badge", earned: true, color: "#93C5FD" },
        { name: "Hive Badge", earned: true, color: "#86EFAC" },
        { name: "Plain Badge", earned: true, color: "#F8FAFC" },
        { name: "Fog Badge", earned: true, color: "#C084FC" },
        { name: "Storm Badge", earned: true, color: "#FB923C" },
        { name: "Mineral Badge", earned: true, color: "#CBD5E1" },
        { name: "Glacier Badge", earned: true, color: "#67E8F9" },
        { name: "Rising Badge", earned: false, color: "#F5B041" },
      ],
      party: [
        { dex: 157, name: "Typhlosion", lv: 44, type: "fire", item: "Charcoal", shiny: false },
        { dex: 181, name: "Ampharos", lv: 41, type: "electric", item: "Magnet", shiny: false },
        { dex: 130, name: "Gyarados", lv: 40, type: "water", item: "Mystic Water", shiny: true },
        { dex: 196, name: "Espeon", lv: 39, type: "psychic", item: "TwistedSpoon", shiny: false },
        { dex: 149, name: "Dragonite", lv: 55, type: "dragon", item: "Leftovers", shiny: false },
        { dex: 214, name: "Heracross", lv: 38, type: "fighting", item: "Scope Lens", shiny: false },
      ],
      tiers: {
        official: {
          percent: 38,
          stars: 1,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 142, total: 256 },
            { key: "badges", value: 7, total: 16 },
            { key: "battle", value: 1, total: 5 },
            { key: "side", value: 2, total: 5 },
          ],
          nextUp: [
            {
              category: "badges",
              title: "Defeat Clair for the Rising Badge",
              detail: "Blackthorn City Gym · Clear the Dragon's Den test",
              current: 7,
              total: 8,
              status: "Target",
            },
            {
              category: "pokedex",
              title: "Register 150 Johto species",
              detail: "Catch 8 more species on Route 44 & Ice Path",
              current: 142,
              total: 150,
            },
            {
              category: "battle",
              title: "Enter the Johto Pokémon League",
              detail: "Challenge the Elite Four & Champion Lance",
              current: 0,
              total: 5,
              idle: true,
            },
            {
              category: "side",
              title: "Obtain 5 Shiny Leaves on a partner",
              detail: "Check Route 32, 33, 34, and National Park",
              current: 2,
              total: 5,
            },
          ],
        },
        absolute: {
          percent: 24,
          stars: 1,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 142, total: 493 },
            { key: "badges", value: 7, total: 16 },
            { key: "battle", value: 1, total: 10 },
            { key: "side", value: 3, total: 14 },
          ],
          nextUp: [
            {
              category: "badges",
              title: "Defeat Clair for the Rising Badge",
              detail: "Unlocks Indigo Plateau & Kanto ferry access",
              current: 7,
              total: 8,
              status: "Target",
            },
            {
              category: "pokedex",
              title: "National Dex Living Set",
              detail: "351 species remaining across Johto, Kanto & Sinnoh",
              current: 142,
              total: 493,
            },
            {
              category: "battle",
              title: "Battle Frontier Colored Prints",
              detail: "Defeat all 5 Frontier Brains (Silver tier)",
              current: 0,
              total: 5,
              idle: true,
            },
            {
              category: "side",
              title: "Break all 10 Pokéathlon Records",
              detail: "Speed, Power, Skill, Stamina & Jump courses",
              current: 3,
              total: 10,
            },
          ],
        },
      },
    },
    {
      id: "platinum",
      title: "Platinum",
      file: "PLATINUM.sav",
      cartridge: "ds",
      accent: "#60A5FA",
      accentRgb: "96, 165, 250",
      glow: "rgba(96, 165, 250, 0.09)",
      trainer: {
        name: "LUCAS",
        id: "#31408",
        time: "64:12",
        money: "₽214,680",
      },
      badges: [
        { name: "Coal Badge", earned: true, color: "#D6D3D1" },
        { name: "Forest Badge", earned: true, color: "#4ADE80" },
        { name: "Cobble Badge", earned: true, color: "#FB923C" },
        { name: "Fen Badge", earned: true, color: "#38BDF8" },
        { name: "Relic Badge", earned: true, color: "#A855F7" },
        { name: "Mine Badge", earned: true, color: "#94A3B8" },
        { name: "Icicle Badge", earned: true, color: "#67E8F9" },
        { name: "Beacon Badge", earned: true, color: "#FACC15" },
      ],
      party: [
        { dex: 392, name: "Infernape", lv: 66, type: "fire", item: "Life Orb", shiny: false },
        { dex: 445, name: "Garchomp", lv: 68, type: "dragon", item: "Yache Berry", shiny: false },
        { dex: 405, name: "Luxray", lv: 63, type: "electric", item: "Zap Plate", shiny: true },
        { dex: 468, name: "Togekiss", lv: 64, type: "fairy", item: "Leftovers", shiny: false },
        { dex: 407, name: "Roserade", lv: 62, type: "grass", item: "Black Sludge", shiny: false },
        { dex: 398, name: "Staraptor", lv: 61, type: "flying", item: "Sharp Beak", shiny: false },
      ],
      tiers: {
        official: {
          percent: 62,
          stars: 3,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 204, total: 210 },
            { key: "badges", value: 8, total: 8 },
            { key: "battle", value: 3, total: 5 },
            { key: "side", value: 3, total: 5 },
          ],
          nextUp: [
            {
              category: "pokedex",
              title: "See the last 6 Sinnoh species",
              detail: "Finish Sinnoh Dex to unlock the National Dex",
              current: 204,
              total: 210,
              status: "Target",
            },
            {
              category: "battle",
              title: "Reach 100-win streak in Battle Tower",
              detail: "Best current streak: 49 wins (Singles)",
              current: 49,
              total: 100,
            },
            {
              category: "side",
              title: "Obtain a Master Rank Contest Ribbon",
              detail: "Cool, Beauty, Cute, Smart, or Tough category",
              current: 0,
              total: 1,
              idle: true,
            },
            {
              category: "badges",
              title: "All 8 Sinnoh Gym Badges earned",
              detail: "Ready for Stark Mountain & League rematches",
              current: 8,
              total: 8,
            },
          ],
        },
        absolute: {
          percent: 46,
          stars: 3,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 318, total: 493 },
            { key: "badges", value: 8, total: 8 },
            { key: "battle", value: 4, total: 10 },
            { key: "side", value: 6, total: 12 },
          ],
          nextUp: [
            {
              category: "battle",
              title: "Earn all 5 Colored Frontier Prints",
              detail: "Tower, Factory, Arcade, Castle & Hall",
              current: 4,
              total: 5,
              status: "Target",
            },
            {
              category: "pokedex",
              title: "Complete the National Pokédex",
              detail: "175 species left via Radar & Dual-Slot encounters",
              current: 318,
              total: 493,
            },
            {
              category: "side",
              title: "Upgrade Villa with every furniture item",
              detail: "Resort Area · 6 / 12 pieces purchased",
              current: 6,
              total: 12,
            },
            {
              category: "battle",
              title: "Collect all 5 Gold Frontier Prints",
              detail: "Requires full Frontier Brain rematches",
              current: 0,
              total: 5,
              idle: true,
            },
          ],
        },
      },
    },
    {
      id: "emerald",
      title: "Emerald",
      file: "EMERALD.sav",
      cartridge: "gba",
      accent: "#34D399",
      accentRgb: "52, 211, 153",
      glow: "rgba(52, 211, 153, 0.09)",
      trainer: {
        name: "BRENDAN",
        id: "#12844",
        time: "92:35",
        money: "₽319,500",
      },
      badges: [
        { name: "Stone Badge", earned: true, color: "#D6D3D1" },
        { name: "Knuckle Badge", earned: true, color: "#FB923C" },
        { name: "Dynamo Badge", earned: true, color: "#FACC15" },
        { name: "Heat Badge", earned: true, color: "#FB7185" },
        { name: "Balance Badge", earned: true, color: "#E2E8F0" },
        { name: "Feather Badge", earned: true, color: "#93C5FD" },
        { name: "Mind Badge", earned: true, color: "#C084FC" },
        { name: "Rain Badge", earned: true, color: "#38BDF8" },
      ],
      party: [
        { dex: 254, name: "Sceptile", lv: 72, type: "grass", item: "Miracle Seed", shiny: false },
        { dex: 376, name: "Metagross", lv: 70, type: "steel", item: "Choice Band", shiny: true },
        { dex: 350, name: "Milotic", lv: 69, type: "water", item: "Leftovers", shiny: false },
        { dex: 373, name: "Salamence", lv: 71, type: "dragon", item: "Lum Berry", shiny: false },
        { dex: 282, name: "Gardevoir", lv: 68, type: "psychic", item: "BrightPowder", shiny: false },
        { dex: 260, name: "Swampert", lv: 67, type: "ground", item: "Soft Sand", shiny: false },
      ],
      tiers: {
        official: {
          percent: 82,
          stars: 4,
          starsMax: 4,
          kpis: [
            { key: "pokedex", value: 200, total: 200 },
            { key: "badges", value: 8, total: 8 },
            { key: "battle", value: 6, total: 7 },
            { key: "side", value: 5, total: 5 },
          ],
          nextUp: [
            {
              category: "battle",
              title: "Win the Battle Pyramid Gold Symbol",
              detail: "Final Frontier facility remaining for Gold Card",
              current: 6,
              total: 7,
              status: "Target",
            },
            {
              category: "side",
              title: "Paintings in Lilycove Art Museum",
              detail: "All 5 Master Rank contest wings completed",
              current: 5,
              total: 5,
            },
            {
              category: "pokedex",
              title: "Hoenn Regional Dex Complete",
              detail: "200 / 200 registered in the Hoenn Dex",
              current: 200,
              total: 200,
            },
            {
              category: "battle",
              title: "Rematch Champion Steven",
              detail: "Meteor Falls · Post-game exhibition battle",
              current: 0,
              total: 1,
              idle: true,
            },
          ],
        },
        absolute: {
          percent: 71,
          stars: 4,
          starsMax: 4,
          kpis: [
            { key: "pokedex", value: 334, total: 386 },
            { key: "badges", value: 8, total: 8 },
            { key: "battle", value: 13, total: 14 },
            { key: "side", value: 14, total: 18 },
          ],
          nextUp: [
            {
              category: "battle",
              title: "Complete 14 / 14 Frontier Symbols",
              detail: "Defeat Pyramid King Brandon (Gold)",
              current: 13,
              total: 14,
              status: "Target",
            },
            {
              category: "pokedex",
              title: "Finish the Gen III National Dex",
              detail: "52 species remaining via trade-in",
              current: 334,
              total: 386,
            },
            {
              category: "side",
              title: "Register every Berry variety (36)",
              detail: "Plant remaining rare Battle Frontier berries",
              current: 29,
              total: 36,
            },
            {
              category: "side",
              title: "Earn all 8 Glass Ornament sculptures",
              detail: "Sootopolis Glass Workshop · Secret Base",
              current: 0,
              total: 8,
              idle: true,
            },
          ],
        },
      },
    },
    {
      id: "legends-za",
      title: "Legends: Z-A",
      file: "main",
      cartridge: "switch",
      accent: "#2DD4BF",
      accentRgb: "45, 212, 191",
      glow: "rgba(45, 212, 191, 0.09)",
      trainer: {
        name: "CALEM",
        id: "#70419",
        time: "41:06",
        money: "₽156,220",
      },
      badges: [
        { name: "Rank Z", earned: true, color: "#2DD4BF" },
        { name: "Rank W", earned: true, color: "#34D399" },
        { name: "Rank S", earned: true, color: "#60A5FA" },
        { name: "Rank N", earned: true, color: "#818CF8" },
        { name: "Rank J", earned: true, color: "#C084FC" },
        { name: "Rank E", earned: true, color: "#F5B041" },
        { name: "Rank B", earned: false, color: "#2DD4BF" },
        { name: "Rank A", earned: false, color: "#2DD4BF" },
      ],
      party: [
        { dex: 448, name: "Lucario", lv: 62, type: "fighting", item: "Lucarionite", shiny: false },
        { dex: 658, name: "Greninja", lv: 60, type: "water", item: "Mystic Water", shiny: true },
        { dex: 282, name: "Gardevoir", lv: 58, type: "psychic", item: "Gardevoirite", shiny: false },
        { dex: 6, name: "Charizard", lv: 61, type: "fire", item: "Charizardite Y", shiny: false },
        { dex: 700, name: "Sylveon", lv: 57, type: "fairy", item: "Pixie Plate", shiny: false },
        { dex: 706, name: "Goodra", lv: 59, type: "dragon", item: "Assault Vest", shiny: false },
      ],
      tiers: {
        official: {
          percent: 54,
          stars: 2,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 186, total: 245 },
            { key: "badges", value: 6, total: 8 },
            { key: "battle", value: 4, total: 7 },
            { key: "side", value: 9, total: 15 },
          ],
          nextUp: [
            {
              category: "badges",
              title: "Advance to Z-A Royale Rank B",
              detail: "Win the promotion match in Prism District",
              current: 6,
              total: 8,
              status: "Target",
            },
            {
              category: "pokedex",
              title: "Complete Lumiose Sector Survey",
              detail: "59 species left across Wild Zones 4–6",
              current: 186,
              total: 245,
            },
            {
              category: "battle",
              title: "Catalog 3 more Rogue Mega Encounters",
              detail: "Night-cycle anomalies around the tower",
              current: 4,
              total: 7,
            },
            {
              category: "side",
              title: "Finish Urban Redevelopment Requests",
              detail: "6 municipal side missions not yet accepted",
              current: 0,
              total: 6,
              idle: true,
            },
          ],
        },
        absolute: {
          percent: 39,
          stars: 2,
          starsMax: 5,
          kpis: [
            { key: "pokedex", value: 186, total: 245 },
            { key: "badges", value: 6, total: 8 },
            { key: "battle", value: 4, total: 12 },
            { key: "side", value: 12, total: 32 },
          ],
          nextUp: [
            {
              category: "pokedex",
              title: "Reach Research Level 10 for all entries",
              detail: "104 species mastered · 141 remaining",
              current: 104,
              total: 245,
              status: "Target",
            },
            {
              category: "badges",
              title: "Reach Z-A Royale Rank A",
              detail: "Defeat the final nocturnal challenger",
              current: 6,
              total: 8,
            },
            {
              category: "battle",
              title: "Collect every Mega Stone in Lumiose",
              detail: "Exchange Mega Shards at Quasartico Inc.",
              current: 4,
              total: 12,
            },
            {
              category: "side",
              title: "Locate all Colorful Screws",
              detail: "Rooftop scaffoldings across all 5 districts",
              current: 0,
              total: 20,
              idle: true,
            },
          ],
        },
      },
    },
  ];

  /* ------------------------------------------------------------
     State & DOM refs
     ------------------------------------------------------------ */
  let activeSaveId = DEMO_SAVES[0].id;
  let activeTier = "official";
  let toastTimer = null;

  const root = document.documentElement;
  const selectorEl = document.getElementById("save-selector");
  const canvasEl = document.getElementById("preview-canvas");
  const trainerCartEl = document.getElementById("trainer-cart");
  const trainerGameEl = document.getElementById("trainer-game");
  const trainerFileEl = document.getElementById("trainer-file");
  const trainerNameEl = document.getElementById("trainer-name");
  const trainerIdEl = document.getElementById("trainer-id");
  const trainerTimeEl = document.getElementById("trainer-time");
  const trainerMoneyEl = document.getElementById("trainer-money");
  const starsRowEl = document.getElementById("stars-row");
  const starsSubEl = document.getElementById("stars-sub");
  const badgesStripEl = document.getElementById("badges-strip");
  const ringFillEl = document.getElementById("ring-fill");
  const ringPctEl = document.getElementById("ring-pct");
  const ringSubEl = document.getElementById("ring-sub");
  const kpiGridEl = document.getElementById("kpi-grid");
  const partyMetaEl = document.getElementById("party-meta");
  const partyGridEl = document.getElementById("party-grid");
  const nextupListEl = document.getElementById("nextup-list");
  const toastEl = document.getElementById("toast");
  const toastTextEl = document.getElementById("toast-text");

  const RING_RADIUS = 40;
  const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS;
  ringFillEl.style.strokeDasharray = `${RING_CIRCUMFERENCE} ${RING_CIRCUMFERENCE}`;

  /* ------------------------------------------------------------
     Rendering Helpers
     ------------------------------------------------------------ */
  function getActiveSave() {
    return DEMO_SAVES.find((s) => s.id === activeSaveId) || DEMO_SAVES[0];
  }

  function applyTheme(save) {
    root.style.setProperty("--game-accent", save.accent);
    root.style.setProperty("--game-accent-rgb", save.accentRgb);
    root.style.setProperty("--game-glow", save.glow);
  }

  function renderSelector() {
    selectorEl.innerHTML = DEMO_SAVES.map((save) => {
      const isActive = save.id === activeSaveId;
      const pct = save.tiers[activeTier].percent;
      return `
        <button
          type="button"
          class="save-slot${isActive ? " is-active" : ""}"
          role="tab"
          aria-selected="${isActive}"
          data-save-id="${save.id}"
          style="--slot-accent: ${save.accent}; --slot-rgb: ${save.accentRgb};"
        >
          <span class="slot-cart">${getCartridgeSvg(save.cartridge, 26)}</span>
          <span class="slot-info">
            <span class="slot-title">${save.title}</span>
            <span class="slot-file mono">${save.file}</span>
          </span>
          <span class="slot-pct mono">${pct}%</span>
        </button>
      `;
    }).join("");

    selectorEl.querySelectorAll(".save-slot").forEach((btn) => {
      btn.addEventListener("click", () => {
        const nextId = btn.dataset.saveId;
        if (nextId === activeSaveId) return;
        activeSaveId = nextId;
        updateView(true);
      });
    });
  }

  function renderTrainerHeader(save, tierData) {
    trainerCartEl.innerHTML = getCartridgeSvg(save.cartridge, 24);
    trainerGameEl.textContent = save.title;
    trainerFileEl.textContent = save.file;
    trainerNameEl.textContent = save.trainer.name;
    trainerIdEl.textContent = save.trainer.id;
    trainerTimeEl.textContent = save.trainer.time;
    trainerMoneyEl.textContent = save.trainer.money;

    starsRowEl.innerHTML = Array.from({ length: tierData.starsMax }, (_, i) =>
      getStarIcon(i < tierData.stars)
    ).join("");
    starsSubEl.textContent = `${tierData.stars} / ${tierData.starsMax} Stars`;

    badgesStripEl.innerHTML = save.badges
      .map((b, i) => getBadgeSvg(i, b.earned, b.color, b.name))
      .join("");
  }

  function renderCompletionStrip(tierData) {
    const pct = Math.max(0, Math.min(100, tierData.percent));
    const offset = RING_CIRCUMFERENCE * (1 - pct / 100);
    ringFillEl.style.strokeDashoffset = String(offset);
    ringPctEl.textContent = `${pct}%`;
    ringSubEl.textContent = activeTier === "official" ? "Official" : "Absolute";

    kpiGridEl.innerHTML = tierData.kpis
      .map((kpi) => {
        const meta = CATEGORY_META[kpi.key];
        const ratio = kpi.total > 0 ? Math.min(100, (kpi.value / kpi.total) * 100) : 0;
        return `
          <div class="kpi-col" style="--kpi-color: ${meta.color};">
            <div class="kpi-head">
              ${getCategoryIcon(kpi.key)}
              <span>${meta.label}</span>
            </div>
            <div class="kpi-value-row">
              <span class="kpi-value mono">${kpi.value}</span>
              <span class="kpi-total mono">/ ${kpi.total}</span>
            </div>
            <div class="kpi-bar" aria-hidden="true">
              <div class="kpi-bar-fill" style="width: ${ratio.toFixed(1)}%;"></div>
            </div>
          </div>
        `;
      })
      .join("");
  }

  function renderParty(save) {
    partyMetaEl.textContent = `${save.party.length} / 6`;
    partyGridEl.innerHTML = save.party
      .map((mon) => {
        const rgb = TYPE_RGB[mon.type] || TYPE_RGB.normal;
        const spritePath = mon.shiny
          ? `${SPRITE_BASE}/shiny/${mon.dex}.png`
          : `${SPRITE_BASE}/${mon.dex}.png`;
        const initials = mon.name.slice(0, 3).toUpperCase();
        return `
          <div class="party-slot" style="--type-rgb: ${rgb};">
            <div class="slot-top">
              <span class="slot-lv mono">${getPokeballMini()}Lv. ${mon.lv}</span>
              ${mon.shiny ? getShinySparkle() : ""}
            </div>
            <div class="sprite-stage">
              <div class="sprite-pool" aria-hidden="true"></div>
              <img
                class="pokemon-sprite"
                src="${spritePath}"
                alt="${mon.name}"
                width="58"
                height="58"
                loading="lazy"
                decoding="async"
                onerror="this.style.display='none';this.nextElementSibling.style.display='inline-block';"
              />
              <span class="sprite-fallback mono" style="display:none;">#${String(mon.dex).padStart(3, "0")} ${initials}</span>
            </div>
            <div class="pokemon-name">${mon.name}</div>
            <div class="pokemon-item">${mon.item}</div>
          </div>
        `;
      })
      .join("");
  }

  function renderNextUp(tierData) {
    nextupListEl.innerHTML = tierData.nextUp
      .map((item, idx) => {
        const meta = CATEGORY_META[item.category] || CATEGORY_META.side;
        const isPriority = idx === 0;
        const isIdle = Boolean(item.idle || item.current === 0);
        const ratio =
          item.total > 0 ? Math.min(100, (item.current / item.total) * 100) : 0;
        const progressLabel = isIdle
          ? `${item.current} / ${item.total} · Upcoming`
          : `${item.current} / ${item.total}`;
        return `
          <li
            class="nextup-row${isPriority ? " is-priority" : ""}${isIdle ? " is-idle" : ""}"
            style="--row-color: ${meta.color};"
          >
            ${getCategoryIcon(item.category, "nextup-cat-icon")}
            <div class="nextup-body">
              <div class="nextup-title-line">
                <span class="nextup-title">${item.title}</span>
                ${isPriority ? `<span class="target-chip">${item.status || "Target"}</span>` : ""}
              </div>
              <span class="nextup-detail">${item.detail}</span>
              <div class="nextup-footer">
                <div class="nextup-track" aria-hidden="true">
                  <div class="nextup-fill" style="width: ${ratio.toFixed(1)}%;"></div>
                </div>
                <span class="nextup-progress mono">${progressLabel}</span>
              </div>
            </div>
          </li>
        `;
      })
      .join("");
  }

  function updateView(animate = false) {
    const save = getActiveSave();
    const tierData = save.tiers[activeTier];
    applyTheme(save);
    renderSelector();

    if (animate) {
      canvasEl.classList.add("is-switching");
      window.setTimeout(() => {
        renderTrainerHeader(save, tierData);
        renderCompletionStrip(tierData);
        renderParty(save);
        renderNextUp(tierData);
        canvasEl.classList.remove("is-switching");
      }, 90);
    } else {
      renderTrainerHeader(save, tierData);
      renderCompletionStrip(tierData);
      renderParty(save);
      renderNextUp(tierData);
    }
  }

  /* ------------------------------------------------------------
     Tier Toggle (Official | Absolute)
     ------------------------------------------------------------ */
  document.querySelectorAll(".tier-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      const nextTier = btn.dataset.tier;
      if (nextTier === activeTier) return;
      activeTier = nextTier;
      document.querySelectorAll(".tier-btn").forEach((b) => {
        const active = b.dataset.tier === activeTier;
        b.classList.toggle("is-active", active);
        b.setAttribute("aria-pressed", String(active));
      });
      updateView(false);
    });
  });

  /* ------------------------------------------------------------
     Download Button Toast Feedback
     ------------------------------------------------------------ */
  function showToast(message) {
    toastTextEl.textContent = message;
    toastEl.classList.add("is-visible");
    toastEl.setAttribute("aria-hidden", "false");
    if (toastTimer) window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(() => {
      toastEl.classList.remove("is-visible");
      toastEl.setAttribute("aria-hidden", "true");
    }, 3600);
  }

  document.querySelectorAll("[data-download-file]").forEach((link) => {
    link.addEventListener("click", () => {
      const file = link.dataset.downloadFile;
      const platform = link.dataset.downloadPlatform;
      showToast(`Starting ${platform} download — ${file}`);
    });
  });

  /* ------------------------------------------------------------
     Latest GitHub Release Version
     ------------------------------------------------------------ */
  const versionLabelEl = document.getElementById("version-label");
  if (versionLabelEl) {
    fetch("https://api.github.com/repos/andreixmanu/pokelog/releases/latest", {
      headers: { Accept: "application/vnd.github+json" },
    })
      .then((res) => (res.ok ? res.json() : null))
      .then((data) => {
        if (data && typeof data.tag_name === "string" && data.tag_name.trim()) {
          versionLabelEl.textContent = data.tag_name.trim();
          versionLabelEl.hidden = false;
        }
      })
      .catch(() => {
        /* Leave hidden if offline or rate-limited */
      });
  }

  /* Initial render */
  updateView(false);
})();
