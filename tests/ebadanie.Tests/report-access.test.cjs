const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

function createReport(clipboard) {
    const success = { hidden: true };
    const error = { hidden: true };
    const context = {
        window: {},
        document: { getElementById: id => id === "report-copy-success" ? success : error },
        navigator: { clipboard }
    };
    vm.runInNewContext(
        fs.readFileSync(path.join(__dirname, "..", "..", "wwwroot", "js", "report-access.js"), "utf8"),
        context);
    return { report: context.window.mindColorsReport, success, error };
}

test("copies the exact private report URL and shows confirmation", async () => {
    let copied;
    const { report, success, error } = createReport({ writeText: async value => { copied = value; } });
    const url = "https://example.test/mindcolors/report#report=test-code";
    await report.copyLink({ dataset: { reportUrl: url } });
    assert.equal(copied, url);
    assert.equal(success.hidden, false);
    assert.equal(error.hidden, true);
});

test("shows an error when clipboard access is rejected or unavailable", async () => {
    for (const clipboard of [undefined, { writeText: async () => { throw new Error("denied"); } }]) {
        const { report, success, error } = createReport(clipboard);
        await report.copyLink({ dataset: { reportUrl: "https://example.test/#report=test-code" } });
        assert.equal(success.hidden, true);
        assert.equal(error.hidden, false);
    }
});

test("direct report links retrieve the fragment and remove it from browser history", () => {
    let replaced;
    const context = {
        window: { location: { hash: "#report=private-code", pathname: "/mindcolors/report", search: "" } },
        history: { state: null, replaceState: (state, title, url) => { replaced = url; } }
    };
    vm.runInNewContext(
        fs.readFileSync(path.join(__dirname, "..", "..", "wwwroot", "js", "report-access.js"), "utf8"),
        context);
    assert.equal(context.window.mindColorsReport.takeCode(), "private-code");
    assert.equal(replaced, "/mindcolors/report");
    context.window.location.hash = "#other=private-code";
    replaced = undefined;
    assert.equal(context.window.mindColorsReport.takeCode(), null);
    assert.equal(replaced, undefined);
});

test("invitation links remove their secret fragment from browser history", () => {
    let replaced;
    const context = {
        window: { location: { hash: "#invitation=private-code", pathname: "/mindcolors/invitation", search: "" } },
        history: { state: null, replaceState: (state, title, url) => { replaced = url; } }
    };
    vm.runInNewContext(
        fs.readFileSync(path.join(__dirname, "..", "..", "wwwroot", "js", "report-access.js"), "utf8"),
        context);
    assert.equal(context.window.mindColorsReport.takeInvitation(), "private-code");
    assert.equal(replaced, "/mindcolors/invitation");
    context.window.location.hash = "#other=private-code";
    assert.equal(context.window.mindColorsReport.takeInvitation(), null);
});
