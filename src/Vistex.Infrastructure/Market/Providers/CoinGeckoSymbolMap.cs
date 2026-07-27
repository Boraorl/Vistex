namespace Vistex.Infrastructure.Market.Providers;

/// <summary>
/// Shared CoinGecko coin-id ↔ Vistex symbol mapping, used by both the live price
/// provider (simple/price) and the historical chart provider (market_chart).
/// </summary>
internal static class CoinGeckoSymbolMap
{
    public static readonly (string CoinGeckoId, string Symbol)[] Coins =
    [
        ("bitcoin", "BTCUSD"),
        ("ethereum", "ETHUSD"),
        ("binancecoin", "BNBUSD"),
        ("solana", "SOLUSD"),
        ("ripple", "XRPUSD"),
        ("cardano", "ADAUSD"),
        ("dogecoin", "DOGEUSD"),
        ("tron", "TRXUSD"),
        ("avalanche-2", "AVAXUSD"),
        ("chainlink", "LINKUSD"),
        ("the-open-network", "TONUSD"),
        ("polkadot", "DOTUSD"),
        ("bitcoin-cash", "BCHUSD"),
        ("near", "NEARUSD"),
        ("uniswap", "UNIUSD"),
        ("litecoin", "LTCUSD"),
        ("cosmos", "ATOMUSD"),
        ("aptos", "APTUSD"),
        ("sui", "SUIUSD"),
        ("filecoin", "FILUSD"),
        ("shiba-inu", "SHIBUSD"),
        ("pepe", "PEPEUSD"),
        ("internet-computer", "ICPUSD"),
        ("render-token", "RENDERUSD"),
        ("immutable-x", "IMXUSD"),
        ("arbitrum", "ARBUSD"),
        ("optimism", "OPUSD"),
        ("injective-protocol", "INJUSD"),
        ("blockstack", "STXUSD"),
        ("celestia", "TIAUSD"),
        ("sei-network", "SEIUSD"),
        ("aave", "AAVEUSD"),
        ("maker", "MKRUSD"),
        ("the-graph", "GRTUSD"),
        ("algorand", "ALGOUSD"),
        ("stellar", "XLMUSD"),
        ("vechain", "VETUSD"),
        ("hedera-hashgraph", "HBARUSD"),
        ("fantom", "FTMUSD"),
        ("the-sandbox", "SANDUSD"),
        ("decentraland", "MANAUSD"),
        ("axie-infinity", "AXSUSD"),
        ("flow", "FLOWUSD"),
        ("elrond-erd-2", "EGLDUSD"),
        ("tezos", "XTZUSD"),
        ("eos", "EOSUSD"),
        ("theta-token", "THETAUSD"),
        ("kaspa", "KASUSD"),
        ("thorchain", "RUNEUSD"),
        ("fetch-ai", "FETUSD"),
        ("bittensor", "TAOUSD"),
        ("worldcoin-wld", "WLDUSD"),
        ("ondo-finance", "ONDOUSD"),
        ("jupiter-exchange-solana", "JUPUSD"),
        ("pyth-network", "PYTHUSD"),
        ("dogwifcoin", "WIFUSD"),
        ("bonk", "BONKUSD"),
        ("floki", "FLOKIUSD"),
        ("gala", "GALAUSD"),
        ("chiliz", "CHZUSD")
    ];

    public static bool TryGetCoinGeckoId(string symbol, out string coinGeckoId)
    {
        foreach (var (id, sym) in Coins)
        {
            if (string.Equals(sym, symbol, StringComparison.OrdinalIgnoreCase))
            {
                coinGeckoId = id;
                return true;
            }
        }

        coinGeckoId = string.Empty;
        return false;
    }
}
