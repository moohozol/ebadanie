const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const script = fs.readFileSync(path.join(__dirname, "..", "..", "wwwroot", "js", "daily-welcome.js"), "utf8");

function storage() {
    const values = new Map();
    return {
        getItem: key => values.get(key) ?? null,
        setItem: (key, value) => values.set(key, value)
    };
}

function welcome(url, localStorage, sessionStorage, date = "2026-12-04T12:00:00") {
    const location = new URL(url);
    class Clock extends Date {
        constructor() { super(date); }
    }
    const context = { window: { location, localStorage, sessionStorage }, Date: Clock };
    vm.runInNewContext(script, context);
    return { ...context.window.ebadanieDailyWelcome, location };
}

test("invitation entry skips the welcome without consuming daily or session limits", () => {
    for (const development of [false, true]) {
        const local = storage();
        const session = storage();
        const entry = welcome("https://ebadanie.com/mindcolors/invitation#invitation=secret", local, session);
        // The invitation component removes the fragment before or after the startup interop call.
        entry.location.hash = "";
        assert.equal(entry.shouldShow(development), false);
        assert.equal(welcome(entry.location, local, session).shouldShow(development), true);
        assert.equal(welcome("https://ebadanie.com/", local, session).shouldShow(development), false);
    }
});

test("ordinary pages and non-invitation fragments retain the welcome", () => {
    for (const url of [
        "https://ebadanie.com/",
        "https://ebadanie.com/mindcolors",
        "https://ebadanie.com/mindcolors#invitation=secret",
        "https://ebadanie.com/mindcolors/invitation",
        "https://ebadanie.com/mindcolors/invitation#invitation=",
        "https://ebadanie.com/mindcolors/invitation#report=secret"
    ]) {
        assert.equal(welcome(url, storage(), storage()).shouldShow(false), true, url);
    }
});

test("production limit is per local day across sessions", () => {
    const local = storage();
    assert.equal(welcome("https://ebadanie.com/", local, storage()).shouldShow(false), true);
    assert.equal(welcome("https://ebadanie.com/", local, storage()).shouldShow(false), false);
    assert.equal(welcome("https://ebadanie.com/", local, storage(), "2026-12-05T12:00:00").shouldShow(false), true);
});

test("development limit is per session, independent of the day", () => {
    const local = storage();
    const session = storage();
    assert.equal(welcome("https://ebadanie.com/", local, session).shouldShow(true), true);
    assert.equal(welcome("https://ebadanie.com/", local, session, "2026-12-05T12:00:00").shouldShow(true), false);
    assert.equal(welcome("https://ebadanie.com/", local, storage()).shouldShow(true), true);
});
