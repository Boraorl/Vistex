export type Quote = {
  symbol: string;
  name: string;
  type: string;
  price: number;
  quoteCurrency: string;
  change24h: number | null;
  changePercent24h: number | null;
  source: string;
  quotedAt: string;
};

export type QuotesResponse = {
  data: Quote[];
};

export type ChartPoint = {
  timestampMs: number;
  price: number;
};

export type ChartData = {
  symbol: string;
  days: number;
  points: ChartPoint[];
};

export type ChartResponse = {
  data: ChartData;
};

export type AssetProfile = {
  symbol: string;
  name: string;
  industry?: string | null;
  exchange?: string | null;
  country?: string | null;
  webUrl?: string | null;
  logoUrl?: string | null;
  marketCapUsd?: number | null;
  ipo?: string | null;
  currency?: string | null;
};

export type AssetProfileResponse = {
  data: AssetProfile;
};

export type MarketStatus = {
  status: string;
  venue: string;
  nextChangeAt?: string | null;
};

export type AssetNextCalendarEvent = {
  id: string;
  title: string;
  when: string;
  currency: string;
  impact: string;
  relevance: number;
};

export type AssetHighImportanceStory = {
  id: string;
  title: string;
  publishedAt: string;
};

export type AssetIntelligence = {
  symbol: string;
  name: string;
  type: string;
  price?: number | null;
  quoteCurrency?: string | null;
  changePercent24h?: number | null;
  quoteSource?: string | null;
  quotedAt?: string | null;
  market: MarketStatus;
  newsCoverage24h: number;
  highImportanceCount24h: number;
  latestHighImportance?: AssetHighImportanceStory | null;
  portfolioWeightPercent?: number | null;
  nextCalendarEvent?: AssetNextCalendarEvent | null;
};

export type AssetIntelligenceResponse = {
  data: AssetIntelligence;
};

export type EconomicImpact = "High" | "Medium" | "Low";
export type EconomicEventType =
  | "Rates"
  | "Cpi"
  | "Gdp"
  | "Pmi"
  | "Employment"
  | "Housing"
  | "Retail"
  | "Trade"
  | "Consumer"
  | "Speech"
  | "Energy"
  | "Inventory"
  | "Crypto"
  | "Unknown"
  | "Other"; // legacy alias — treat as Unknown
export type EconomicSurprise = "Beat" | "Miss" | "Inline";

export type EconomicEvent = {
  id: string;
  when: string;
  currency: string;
  title: string;
  impact: EconomicImpact | string;
  eventType?: EconomicEventType | string | null;
  surprise?: EconomicSurprise | string | null;
  forecast?: string | null;
  previous?: string | null;
  actual?: string | null;
  relevance?: number | null;
  affectedSymbols?: string[] | null;
  matchedRules?: string[] | null;
};

export type EconomicEventsResponse = {
  data: EconomicEvent[];
};

export type BookHoldingHit = {
  symbol: string;
  relevance: number;
  weightPercent: number;
};

export type BookRelatedEvent = {
  id: string;
  when: string;
  currency: string;
  title: string;
  impact: EconomicImpact | string;
  eventType?: EconomicEventType | string | null;
  bookImpact: number;
  coveredWeightPercent: number;
  channel: "direct" | "quote-macro" | "risk-beta" | string;
  holdingHits: BookHoldingHit[];
  affectedSymbols?: string[] | null;
  forecast?: string | null;
  previous?: string | null;
  actual?: string | null;
};

export type BookRelatedEventsResponse = {
  data: BookRelatedEvent[];
};

export type NewsSourceRef = {
  source: string;
  url: string;
  publishedAt?: string | null;
};

export type NewsCategory = "Macro" | "Equity" | "Crypto" | "FX" | "Commodity";
export type NewsImportance = "High" | "Medium" | "Low";
export type NewsSentiment = "Positive" | "Negative" | "Neutral";

export type NewsArticle = {
  id: string;
  title: string;
  url: string;
  source: string;
  publishedAt: string;
  summary?: string | null;
  imageUrl?: string | null;
  sourceCount?: number;
  alsoReportedBy?: NewsSourceRef[] | null;
  category?: NewsCategory | string | null;
  importance?: NewsImportance | string | null;
  sentiment?: NewsSentiment | string | null;
  categoryConfidence?: number | null;
  importanceConfidence?: number | null;
  sentimentConfidence?: number | null;
  sourceReliability?: number | null;
  symbols?: string[] | null;
};

export type NewsProviderHealth = {
  providerName: string;
  status: string;
  lastSuccessAt?: string | null;
  lastFailureAt?: string | null;
  lastError?: string | null;
  lastItemCount: number;
  lastLatencyMs: number;
  consecutiveFailures: number;
};

export type NewsArticleDetail = NewsArticle & {
  contentHtml?: string | null;
};

export type NewsResponse = {
  data: NewsArticle[];
};

export type NewsDetailResponse = {
  data: NewsArticleDetail;
};

export type TransactionSide = "Buy" | "Sell";

export type PortfolioTransaction = {
  id: string;
  symbol: string;
  assetName: string;
  assetType: string;
  side: TransactionSide;
  quantity: number;
  pricePerUnit: number;
  feeAmount: number;
  quoteCurrency: string;
  executedAt: string;
  note?: string | null;
};

export type PortfolioTransactionsResponse = {
  data: PortfolioTransaction[];
};

export type PortfolioTransactionResponse = {
  data: PortfolioTransaction;
};

export type PortfolioHolding = {
  symbol: string;
  assetName: string;
  assetType: string;
  quoteCurrency: string;
  quantity: number;
  averageCost: number;
  costBasis: number;
  currentPrice: number;
  marketValue: number;
  unrealizedPnl: number;
  unrealizedPnlPercent: number | null;
  realizedPnl: number;
  dayChangePercent: number | null;
  dayChangeValue: number;
  marketValueBase: number;
  unrealizedPnlBase: number;
  dayChangeValueBase: number;
  isPriceStale: boolean;
  fxRateToBase: number;
};

/** Generic allocation slice — `key` is a symbol, asset class or currency code
 * depending on which breakdown this slice came from. */
export type PortfolioAllocationSlice = {
  key: string;
  marketValueBase: number;
  percent: number;
};

export type PortfolioSummary = {
  baseCurrency: string;
  totalMarketValue: number;
  totalCostBasis: number;
  totalUnrealizedPnl: number;
  totalUnrealizedPnlPercent: number | null;
  totalRealizedPnl: number;
  totalDayChangeValue: number;
  totalDayChangePercent: number | null;
  holdingsCount: number;
  allocationByClass: PortfolioAllocationSlice[];
  allocationByAsset: PortfolioAllocationSlice[];
  allocationByCurrency: PortfolioAllocationSlice[];
  holdings: PortfolioHolding[];
};

export type PortfolioSummaryResponse = {
  data: PortfolioSummary;
};

export type PortfolioPerformanceRange = "1d" | "7d" | "30d" | "all";

export type PortfolioPerformanceCoverage = "Full" | "Partial" | "Empty";

export type PortfolioPerformancePoint = {
  timestampUtc: string;
  totalValueBase: number;
};

export type PortfolioPerformance = {
  range: string;
  baseCurrency: string;
  coverage: PortfolioPerformanceCoverage;
  points: PortfolioPerformancePoint[];
};

export type PortfolioPerformanceResponse = {
  data: PortfolioPerformance;
};
