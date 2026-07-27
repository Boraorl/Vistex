/**
 * Capture README demo screenshots against a running stack at :3000.
 * Requires: npm i -D playwright && npx playwright install chromium
 * Usage: node scripts/capture-screenshots.mjs
 */
import { chromium } from "playwright";
import path from "node:path";
import { fileURLToPath } from "node:url";
import fs from "node:fs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const OUT = path.resolve(__dirname, "../../docs/screenshots");
const BASE = process.env.VISTEX_FE_URL || "http://127.0.0.1:3000";
const API = process.env.VISTEX_API_URL || "http://127.0.0.1:5080";

fs.mkdirSync(OUT, { recursive: true });

async function pickSymbol() {
  try {
    const res = await fetch(`${API}/api/v1/market/quotes`);
    const json = await res.json();
    const qs = json.data || [];
    const finnhub = qs.find((q) => String(q.source || "").startsWith("finnhub"));
    return (finnhub || qs[0] || { symbol: "AAPL" }).symbol;
  } catch {
    return "AAPL";
  }
}

async function prepare(page) {
  await page.addInitScript(() => {
    try {
      localStorage.setItem("vistex-theme", "dark");
    } catch {
      /* ignore */
    }
  });
  await page.setViewportSize({ width: 1600, height: 1000 });
}

async function waitSettled(page) {
  await page.waitForLoadState("networkidle", { timeout: 25000 }).catch(() => {});
  await page.waitForTimeout(1800);
  await page.evaluate(() => document.documentElement.setAttribute("data-theme", "dark"));
}

async function shot(page, name) {
  const file = path.join(OUT, name);
  const jpeg = name.endsWith(".jpg");
  await page.screenshot({
    path: file,
    fullPage: false,
    type: jpeg ? "jpeg" : "png",
    quality: jpeg ? 88 : undefined,
  });
  console.log(`wrote ${name} (${Math.round(fs.statSync(file).size / 1024)}KB)`);
}

const symbol = await pickSymbol();
console.log("asset symbol:", symbol);

const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ colorScheme: "dark", deviceScaleFactor: 1 });
await prepare(page);

// HOME — hero viewport only
await page.goto(`${BASE}/`, { waitUntil: "domcontentloaded", timeout: 90000 });
await waitSettled(page);
await page.evaluate(() => window.scrollTo(0, 0));
await page.waitForTimeout(400);
await shot(page, "home.jpg");

// HEATMAP — element capture; hide sticky header so it does not overlay
const heatmap = page.locator(".heatmap").first();
await heatmap.waitFor({ state: "visible", timeout: 45000 });
await page.evaluate(() => {
  const el = document.querySelector(".heatmap");
  const header = document.querySelector("header");
  const offset = header ? header.getBoundingClientRect().height + 8 : 80;
  if (el) {
    const top = el.getBoundingClientRect().top + window.scrollY - offset;
    window.scrollTo(0, Math.max(0, top));
  }
  document.querySelectorAll("header").forEach((n) => {
    n.style.setProperty("visibility", "hidden");
  });
});
await page.waitForTimeout(900);
await heatmap.screenshot({
  path: path.join(OUT, "heatmap.jpg"),
  type: "jpeg",
  quality: 88,
});
console.log(`wrote heatmap.jpg (element)`);

for (const [route, file] of [
  ["/news", "news.png"],
  ["/portfolio", "portfolio.png"],
  ["/calendar", "calendar.png"],
  [`/asset/${encodeURIComponent(symbol)}`, "asset.png"],
]) {
  await page.goto(`${BASE}${route}`, { waitUntil: "domcontentloaded", timeout: 90000 });
  await waitSettled(page);
  await shot(page, file);
}

await browser.close();

const a = fs.readFileSync(path.join(OUT, "home.jpg"));
const b = fs.readFileSync(path.join(OUT, "heatmap.jpg"));
if (Buffer.compare(a, b) === 0) {
  console.error("ERROR: home.jpg and heatmap.jpg are identical");
  process.exit(1);
}
console.log("ok: home and heatmap differ");
