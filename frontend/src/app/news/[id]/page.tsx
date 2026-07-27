import { NewsDetailClient } from "@/components/NewsDetailClient";

type Props = {
  params: Promise<{ id: string }>;
};

export default async function NewsDetailPage({ params }: Props) {
  const { id } = await params;
  return <NewsDetailClient id={id} />;
}
