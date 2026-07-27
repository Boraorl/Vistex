import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Enables the lean Docker image under frontend/Dockerfile (copies .next/standalone).
  output: "standalone",
};

export default nextConfig;
