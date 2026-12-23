// Opens the production build in a real browser, on top of the mocked API, and walks through its pages.
// A dependency that still compiles but no longer boots, federates or renders fails here.
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { extname, join } from "node:path";
import { after, before, test } from "node:test";
import { chromium } from "playwright-core";

const ROOT = join(import.meta.dirname, "../dist/leagueoflegends.front/browser");
// MSW controls the whole origin, so the app asks for its worker at the root.
const WORKER = join(import.meta.dirname, "../node_modules/msw/lib/mockServiceWorker.js");
const MIME = { ".html": "text/html", ".js": "text/javascript", ".json": "application/json", ".css": "text/css" };
// Each page, with a text that only shows once its data is loaded.
const PAGES = {
    "league-of-legends": "Mid looking for a jungle duo",
    "league-of-legends/sheet": "Climbing soloQ after work",
    "league-of-legends/search?type=teams": "Gold Lantern",
    "league-of-legends/search?type=players": "MiniLancer",
};

let server, browser, origin;

before(async () => {
    server = createServer(async (request, response) => {
        const path = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
        const file = extname(path) ? path : `${path.split("/")[1]}/index.html`;
        try {
            const body = await readFile(path === "/mockServiceWorker.js" ? WORKER : join(ROOT, file));
            response.writeHead(200, { "Content-Type": MIME[extname(file)] ?? "application/octet-stream" }).end(body);
        } catch {
            response.writeHead(404).end();
        }
    });
    await new Promise((resolve) => server.listen(0, "localhost", resolve));
    origin = `http://localhost:${server.address().port}`;
    browser = await chromium.launch({
        executablePath: process.env.CHROME_BIN,
        // Nothing but this test answers: avatars and fonts hosted elsewhere must not decide the result.
        args: ["--no-sandbox", "--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE localhost"],
    });
});

after(async () => {
    await browser?.close();
    server?.close();
});

async function open(t, path) {
    const page = await browser.newPage();
    page.setDefaultTimeout(20_000);
    t.after(() => page.close());
    page.errors = [];
    page.on("pageerror", (error) => page.errors.push(error.message));
    page.on("console", (message) => {
        // The realtime hub and the images are not served here.
        const expected = /^Failed to load resource|negotiation|Failed to start the connection/;
        if (message.type() === "error" && !expected.test(message.text())) page.errors.push(message.text());
    });
    page.on("response", (response) => {
        if (response.url().startsWith(origin) && response.status() >= 400) {
            page.errors.push(`${response.status()} ${response.url()}`);
        }
    });
    await page.goto(`${origin}/${path}`);
    return page;
}

for (const locale of ["en-US", "fr-FR"]) {
    for (const [path, text] of Object.entries(PAGES)) {
        test(`${locale}/${path} renders`, async (t) => {
            const page = await open(t, `${locale}/${path}`);

            await page.getByText(text).first().waitFor();

            assert.deepEqual(page.errors, []);
        });
    }
}

test("The remote exposes its routes and shares Angular as a singleton", async () => {
    const entry = JSON.parse(await readFile(join(ROOT, "en-US/remoteEntry.json"), "utf8"));

    assert.deepEqual(
        entry.exposes.map((e) => e.key),
        ["./Routes"],
    );
    for (const name of [
        "@angular/core",
        "@angular/common",
        "@angular/router",
        "@nebular/theme",
        "@gamerscommunity-dev/gc-ui",
    ]) {
        const shared = entry.shared.find((s) => s.packageName === name);
        assert.ok(shared?.singleton, `${name} is not shared as a singleton`);
    }
});

test("A player rewrites a presentation and opens the layout editor", async (t) => {
    const page = await open(t, "en-US/league-of-legends/sheet");

    await page.getByRole("button", { name: "Edit data" }).nth(1).click();
    const editor = page.locator(".ProseMirror");
    await editor.fill("Reborn in the tests");
    await editor.press("ControlOrMeta+a");
    await page.getByRole("button", { name: "B", exact: true }).click();
    await page.getByRole("button", { name: "Save" }).click();
    await editor.waitFor({ state: "detached" });
    await page.locator("strong", { hasText: "Reborn in the tests" }).waitFor();

    await page.getByRole("button", { name: "Edit", exact: true }).click();
    await page.locator("gridster.display-grid").waitFor();
    assert.deepEqual(page.errors, []);
});
