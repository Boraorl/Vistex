import { AssetDetailPage } from "@/components/AssetDetailPage";

type Props = {
  params: Promise<{ symbol: string }>;
};

export default async function AssetPage({ params }: Props) {
  const { symbol } = await params;
  return <AssetDetailPage symbol={symbol} />;
}
