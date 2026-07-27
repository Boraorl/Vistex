import { Suspense } from "react";
import { PortfolioPage } from "@/components/PortfolioPage";

export default function Portfolio() {
  return (
    <Suspense fallback={null}>
      <PortfolioPage />
    </Suspense>
  );
}
