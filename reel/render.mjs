// Renders reel.html to assets/noto-film.mp4, frame by frame.
// Needs: a static server on the site root (python -m http.server 8765), playwright-core, ffmpeg on PATH.
// CHROME=<path to chrome.exe> node render.mjs
import { chromium } from "playwright-core";
import { spawn } from "node:child_process";

const BASE = process.env.BASE || "http://localhost:8765";
const OUT = process.env.OUT || "assets";
const FPS = 30;

const browser = await chromium.launch({ executablePath: process.env.CHROME });
const page = await browser.newPage({ viewport: { width: 1920, height: 1080 } });
await page.goto(`${BASE}/reel/reel.html`, { waitUntil: "networkidle" });
await page.evaluate(() => document.fonts.ready);
const dur = await page.evaluate(() => window.DURATION);

const ff = spawn("ffmpeg", ["-y", "-f", "image2pipe", "-framerate", String(FPS), "-c:v", "mjpeg", "-i", "-",
  "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "slow", "-crf", "22", "-movflags", "+faststart",
  `${OUT}/noto-film.mp4`], { stdio: ["pipe", "inherit", "inherit"] });

for (let f = 0; f < dur * FPS; f++) {
  await page.evaluate((t) => window.seek(t), f / FPS);
  const buf = await page.screenshot({ type: "jpeg", quality: 92 });
  if (!ff.stdin.write(buf)) await new Promise((r) => ff.stdin.once("drain", r));
  if (f % 60 === 0) process.stdout.write(`frame ${f}/${dur * FPS}\n`);
}
ff.stdin.end();
await new Promise((r) => ff.on("close", r));

await page.evaluate(() => window.seek(10));
await page.screenshot({ path: `${OUT}/noto-film-poster.jpg`, type: "jpeg", quality: 85 });

// social card: the hero, drawer out
const og = await browser.newPage({ viewport: { width: 1200, height: 630 } });
await og.goto(`${BASE}/reel/reel.html`, { waitUntil: "networkidle" });
await og.setViewportSize({ width: 1920, height: 1080 });
await og.evaluate(() => window.seek(24.5));
await og.screenshot({ path: `${OUT}/og.png`, clip: { x: 360, y: 225, width: 1200, height: 630 } });
await browser.close();
