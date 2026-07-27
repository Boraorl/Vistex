export type HomeSectionKey = "equity" | "bist" | "forex" | "crypto" | "commodity";

export type HomeSectionDef = {
  key: HomeSectionKey;
  type: string;
  title: string;
  href: string;
};

/** Shared by the home market grid and the "customize" preferences panel. */
export const HOME_SECTIONS: HomeSectionDef[] = [
  { key: "equity", type: "Equity", title: "Forex", href: "/forex" },
  { key: "bist", type: "Bist", title: "BIST", href: "/bist" },
  { key: "forex", type: "Forex", title: "Currencies", href: "/currencies" },
  { key: "crypto", type: "Crypto", title: "Crypto", href: "/crypto" },
  { key: "commodity", type: "Commodity", title: "Commodities", href: "/commodities" },
];
