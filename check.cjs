const { chromium } = require("playwright");
const assert = require("node:assert/strict");

(async () => {
  const browser = await chromium.launch({channel: "chrome", args: ["--enable-unsafe-swiftshader"]});
  try {
    const page = await browser.newPage();
    const errors = [];
    page.on("pageerror", error => { console.error(error); errors.push(error.message); });
    page.on("console", msg => {
      console.log(msg.text().slice(0, 300));
      if (msg.type() === "error") errors.push(msg.text());
    });
    await page.goto("http://127.0.0.1:18765/");
    await page.waitForFunction(() => /Failed|Verified/.test(document.querySelector("#status").textContent));
    const rows = await page.locator("tbody tr").evaluateAll(list =>
      list.map(row => Array.from(row.cells, cell => cell.textContent)));
    assert.deepEqual(rows.map(r => Number(r[0])), [8, 128, 1024]);
    assert.match(await page.locator("#status").textContent(), /^Verified/);
    for (const row of rows) {
      assert.equal(row.length, 4);
      assert(Number(row[1]) > 0 && Number(row[2]) > 0);
      if (process.argv.includes("--public-only")) assert.equal(row[3], "—");
      else assert(Number(row[3]) > 0);
    }
    assert.deepEqual(errors, []);
    console.log(browser.version(), rows);
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
