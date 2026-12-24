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
        // Nothing but this test answers: avatars hosted elsewhere must not decide the result.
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

/** Opens the menu of a chat message and picks an entry; the menu lives outside the message. */
async function pickInMenu(page, message, entry) {
    await message.getByRole("button", { name: /^Actions/ }).click();
    await page.locator("nb-popover").getByRole("button", { name: entry }).click();
}

/** Picks the rule in the dialog, and answers the request the page sends. */
async function answerDialog(page, action, { text, submit }) {
    const dialog = page.getByRole("dialog");
    await dialog.getByRole("radio", { name: "Private information" }).check();
    if (text) {
        assert.equal(await dialog.getByRole("button", { name: submit }).isDisabled(), true);
        await dialog.getByRole("textbox").fill(text);
    }
    const sent = page.waitForRequest((request) => request.url().endsWith(action));
    await dialog.getByRole("button", { name: submit }).click();
    return (await sent).postDataJSON();
}

test("Only a moderator can delete the messages of a public chat", async (t) => {
    const player = await open(t, "en-US/league-of-legends");
    await player
        .locator("gc-lfg-chat article", { hasText: "Jungle main LF duo mid" })
        .getByRole("button", { name: /^Actions/ })
        .click();
    await player.locator("nb-popover").getByRole("button", { name: "Report" }).waitFor();
    assert.equal(await player.locator("nb-popover").getByRole("button", { name: "Delete" }).count(), 0);

    const page = await open(t, "en-US/league-of-legends?moderator");
    const message = page.locator("gc-lfg-chat article", { hasText: "Jungle main LF duo mid" });
    await pickInMenu(page, message, "Delete");
    await page.getByRole("dialog").getByRole("button", { name: "Cancel" }).click();
    await page.getByRole("dialog").waitFor({ state: "detached" });
    await pickInMenu(page, message, "Delete");
    const sent = await answerDialog(page, "/LfgAds/actions/Delete", {
        text: "Shares a phone number",
        submit: "Delete and tell the author",
    });
    assert.deepEqual([sent.rule, sent.explanation], ["privacy", "Shares a phone number"]);
    await message.waitFor({ state: "detached" });
    await page.locator("gc-lfg-chat").getByText("Message deleted by a moderator").waitFor();
    assert.deepEqual(page.errors, []);
});

test("A player reports a chat message, once", async (t) => {
    const page = await open(t, "en-US/league-of-legends");
    const message = page.locator("gc-lfg-chat article", { hasText: "Jungle main LF duo mid" });
    await pickInMenu(page, message, "Report");
    const sent = await answerDialog(page, "/LfgAds/actions/Report", { submit: "Send the report" });
    assert.equal(sent.rule, "privacy");
    await page.locator("nb-popover").waitFor({ state: "detached" });
    await message.getByRole("button", { name: /^Actions/ }).click();
    assert.equal(await page.locator("nb-popover").getByRole("button", { name: "Reported" }).isDisabled(), true);
    assert.deepEqual(page.errors, []);
});

test("A player deletes their own chat message, which leaves no trace", async (t) => {
    const page = await open(t, "en-US/league-of-legends");
    const chat = page.locator("gc-lfg-chat").first();
    await chat.locator("nb-chat-form input").fill("Posted by mistake");
    await chat.locator("nb-chat-form input").press("Enter");
    const message = chat.locator("article", { hasText: "Posted by mistake" });
    await message.getByRole("button", { name: /^Actions/ }).click();
    assert.equal(await page.locator("nb-popover").getByRole("button", { name: "Report" }).count(), 0);
    await page.locator("nb-popover").getByRole("button", { name: "Delete" }).click();
    await page.getByRole("button", { name: "Confirm" }).click();
    await message.waitFor({ state: "detached" });
    assert.equal(await chat.getByText("Message deleted by a moderator").count(), 0);
    assert.deepEqual(page.errors, []);
});

test("A refused message goes back to the composer", async (t) => {
    const page = await open(t, "en-US/league-of-legends");
    const chat = page.locator("gc-lfg-chat").first();
    const composer = chat.locator("nb-chat-form input");
    await composer.fill("https://evil.example");
    const refused = page.waitForResponse((response) => response.url().endsWith("/LfgAds/actions/Create"));
    await composer.press("Enter");
    await refused;
    await page.waitForFunction(() => document.querySelector("nb-chat-form input")?.value === "https://evil.example");
    assert.equal(await chat.locator("article", { hasText: "evil.example" }).count(), 0);
});

test("A moderator deletes a post from the wall of a team they are not in", async (t) => {
    const page = await open(t, "en-US/league-of-legends/search?type=teams&moderator");

    await page.getByRole("link", { name: /^Silent Ward#/ }).click();
    await page.getByRole("button", { name: "Wall" }).click();
    const post = page.locator("gc-entity-wall li", { hasText: "Tryout custom games Thursday" });
    await post.getByRole("button", { name: "Delete" }).click();
    const sent = await answerDialog(page, "/GamePosts/actions/Delete", {
        text: "Shares a phone number",
        submit: "Delete and tell the author",
    });
    assert.deepEqual([sent.rule, sent.explanation], ["privacy", "Shares a phone number"]);
    await post.waitFor({ state: "detached" });
    assert.equal(await page.getByText("Awaiting review").count(), 0);
    assert.deepEqual(page.errors, []);
});
