// Noto's screens, drawn in HTML from the app's own layout (MainWindow.xaml, SettingsPage.xaml)
// and theme tokens, as of v0.3.0. Shared by the landing page and the film (reel/reel.html).
(function () {
  const ic = (n) => `<svg viewBox="0 0 16 16"><use href="#i-${n}"/></svg>`;
  const home = () => `
    <div class="a-head big"><span class="t"><span>Folders</span></span><span class="ib">${ic("plus")}</span><span class="ib">${ic("more")}</span></div>`;
  const field = `<div class="input">${ic("search")}<span>Search notes</span><span class="hint-k">Ctrl F</span></div>`;
  const head = (title, sub) => `
    <div class="a-head">
      <span class="ib">${ic("back")}</span>
      <span class="t"><span>${title}<small>${sub}</small></span></span>
      <span class="ib">${ic("search")}</span><span class="ib">${ic("more")}</span>
    </div>`;
  const task = (t, done) => `<li class="${done ? "done" : ""}"><span class="box"></span><span class="tx">${t}</span></li>`;
  const newNote = `<span class="new"><i>${ic("plus")}</i>New note</span>`;
  const foot = (left) => `<div class="a-foot"><span>${left || ""}</span>${newNote}</div>`;
  const folder = (n, c, pin) => `<div class="folder"><span class="tile">${ic("folder")}</span><span class="nm">${n}<small>${c} notes</small></span>${pin ? `<span class="pin">${ic("pin")}</span>` : ""}<span class="go">${ic("hide")}</span></div>`;
  const caps = (keys, cls) => `<span class="caps ${cls}">${keys.split("+").map((k) => `<b>${k}</b>`).join("")}</span>`;

  const S = {
    folders: () => `
      ${home()}
      <div class="a-body">
        ${field}
        <div class="list">
          ${folder("Work", 12, true).replace('class="folder"', 'class="folder sel"')}
          ${folder("Invoice service", 7, true)}
          ${folder("Reading list", 23)}
          ${folder("Recipes", 9)}
          ${folder("Ideas", 31)}
          ${folder("Trip to Lisbon", 5)}
          ${folder("Snippets", 18)}
        </div>
      </div>
      ${foot(`${ic("trash")} Recycle Bin`)}`,

    cards: () => `
      ${head("Work", "5 notes")}
      <div class="a-body">
        <div class="card c1"><span class="pinned">${ic("pin")}</span><h4>Staging</h4><p>key <code class="ic">stg_4f9a…e21</code></p><p>VPN first, then <span class="lnk">dash.internal</span></p></div>
        <div class="card c3"><h4>Sprint 48</h4><ul>${task("Rounding rule — ask Priya")}${task("Invoice PDF footer", true)}${task("Retry queue on 503")}</ul></div>
        <div class="card"><h4>1:1 with Sam</h4><p>Wants the release notes earlier. Move review to Tuesdays?</p><span class="fold">3 more lines</span></div>
        <div class="card c2"><h4>Brand colours</h4><p><span class="swatch" style="background:#ff6a4d"></span> #FF6A4D &nbsp;<span class="swatch" style="background:#e83a6e"></span> #E83A6E</p></div>
        <div class="card c5"><h4>Call list</h4><ul><li class="bul">Dentist — Thu</li><li class="bul">Landlord re: boiler</li></ul></div>
      </div>
      ${foot()}`,

    editor: () => `
      ${head("Ideas", "31 notes")}
      <div class="a-body">
        <div class="card c4 edit">
          <div class="ed-h1">Weekend workshop</div>
          <p>Keep it <b>small</b>: six people, one table, <i>no slides</i>.</p>
          <div class="ed-h2">Before</div>
          <ul>${task("Book the room", true)}${task("Order paper &amp; markers", true)}${task("Send the brief<span class=\"caret\"></span>")}</ul>
          <div class="quote">Make the thing, then talk about it.</div>
          <p>Run <code class="ic">npm run print</code> for handouts.</p>
          <div class="toolbar"><span class="ib">B</span><span class="ib"><i>I</i></span><span class="ib"><s>S</s></span><span class="ib">${ic("palette")}</span><span class="ib">${ic("more")}</span></div>
        </div>
        <div class="card"><h4>Tiny app ideas</h4><p>A clock that only shows the next meeting.</p></div>
      </div>
      ${foot()}`,

    search: () => `
      ${home()}
      <div class="a-body">
        <div class="input on">${ic("search")}<b>invoice</b><span class="caret"></span><span class="x">✕</span></div>
        <div class="group-cap">4 notes</div>
        <div class="card c3"><h4><span class="mark">Invoice</span> PDF footer</h4><p>Company number and VAT go under the total…</p><div class="meta">${ic("folder")} Work</div></div>
        <div class="card"><h4>Retry policy</h4><p>…the <span class="mark">invoice</span> mail retries three times, then holds…</p><div class="meta">${ic("folder")} Invoice service</div></div>
        <div class="card c1"><h4>Freelance — March</h4><p>Send <span class="mark">invoice</span> #0312 to Marta by Friday.</p><div class="meta">${ic("folder")} Journal</div></div>
        <div class="card"><h4>Tax notes</h4><p>Keep every <span class="mark">invoice</span> for six years.</p><div class="meta">${ic("folder")} Ideas</div></div>
      </div>`,

    pictures: () => `
      ${head("Trip to Lisbon", "5 notes")}
      <div class="a-body">
        <div class="card c1"><h4>Day 2 — Alfama</h4><div class="pic"></div><p>Tram 28 before nine, or don't bother.</p></div>
        <div class="card"><h4>Tickets</h4><div class="shortcut"><span class="ico"></span><span>boarding-pass.pdf<small>Downloads</small></span></div></div>
        <div class="card c2"><h4>Miradouro</h4><div class="pic b"></div></div>
      </div>
      <div class="preview" data-preview>
        <div class="bar"><span>Day 2 — Alfama</span><span>1 of 2</span></div>
        <div class="pic"></div>
        <div class="bar"><span>← → move</span><span>Esc close</span></div>
      </div>`,

    bin: () => `
      <div class="a-head"><span class="ib">${ic("back")}</span><span class="t"><span>Recycle Bin<small>4 items</small></span></span><span class="ib">${ic("more")}</span></div>
      <div class="a-body">
        <div class="list">
          <div class="bin-row"><span class="tile">${ic("folder")}</span><span class="nm">Old project<small>14 notes · 3 days ago</small></span></div>
          <div class="bin-row sel"><span class="tile">${ic("trash")}</span><span class="nm">Draft — pricing page<small>From Work · yesterday</small></span></div>
          <div class="bin-row"><span class="tile">${ic("trash")}</span><span class="nm">Wi-Fi at the office<small>From Snippets · today</small></span></div>
          <div class="bin-row"><span class="tile">${ic("trash")}</span><span class="nm">Groceries (week 47)<small>From Groceries · today</small></span></div>
        </div>
        <div style="display:flex;gap:8px;justify-content:flex-end"><span class="pill-btn red">Delete permanently</span><span class="pill-btn">Restore</span></div>
        <div class="set-title">Automatic backup</div>
        <div class="set-group">
          <div class="set-row"><span>Back up automatically<small>The last 7 are kept</small></span><span class="tog on"></span></div>
          <div class="set-row"><span>How often</span><span class="rec">Every 15 minutes</span></div>
        </div>
      </div>`,

    settings: () => `
      <div class="a-head"><span class="t" style="font-size:13px;color:var(--tx2);font-weight:600"><span>Noto Settings</span></span></div>
      <div class="a-body">
        <div class="set-page"><span>Shortcuts</span>${ic("down")}</div>
        <p class="set-hint">Click the keys to change them.</p>
        <div class="set-title">From any app</div>
        <div class="set-group">
          <div class="set-row"><span>Show and hide Noto</span><span class="tog on"></span>${caps("Ctrl+Alt+Win+Space", "on under")}</div>
          <div class="set-row"><span>New note</span><span class="tog on"></span>${caps("Ctrl+Shift+Win+N", "on under")}</div>
          <div class="set-row"><span>Search</span><span class="tog"></span>${caps("Ctrl+Shift+Win+F", "under")}</div>
        </div>
        <div class="set-title">Inside Noto</div>
        <div class="set-group">
          <div class="set-row"><span>New note or folder</span>${caps("Ctrl+N", "fixed")}</div>
          <div class="set-row"><span>Search</span>${caps("Ctrl+F", "fixed")}</div>
          <div class="set-row"><span>Keep Noto open</span>${caps("Ctrl+D", "fixed")}</div>
        </div>
      </div>`,

    wide: () => `
      <div class="pane">
        <div class="a-head big"><span class="t"><span>Folders</span></span><span class="ib">${ic("plus")}</span></div>
        <div class="a-body">
          <div class="input">${ic("search")}<span>Search</span></div>
          ${[["Work", 12, 1], ["Invoice service", 7], ["Reading list", 23], ["Recipes", 9], ["Ideas", 31], ["Trip to Lisbon", 5]].map(([n, c, on]) => `<div class="prow ${on ? "on" : ""}">${ic("folder")}<span class="nm">${n}</span><span class="ct">${c}</span></div>`).join("")}
        </div>
        <div class="a-foot"><span>${ic("trash")} Recycle Bin</span></div>
      </div>
      <div class="main">
        <div class="a-head"><span class="t"><span>Work<small>12 notes</small></span></span><span class="ib">${ic("more")}</span></div>
        <div class="a-body">
          <div class="card c1"><span class="pinned">${ic("pin")}</span><h4>Staging</h4><p>key <code class="ic">stg_4f9a…e21</code> — VPN first, then <span class="lnk">dash.internal</span></p></div>
          <div class="card c3"><h4>Sprint 48</h4><ul>${task("Rounding rule — ask Priya")}${task("Invoice PDF footer", true)}${task("Retry queue on 503")}</ul></div>
          <div class="card"><h4>1:1 with Sam</h4><p>Wants the release notes earlier. Move review to Tuesdays?</p><span class="fold">3 more lines</span></div>
        </div>
        ${foot()}
      </div>`,

    openbar: () => `
      <div class="openbar-scene">
        <div class="ghost"></div>
        <div class="drop-file"><div class="shortcut"><span class="ico"></span></div>notes.pdf</div>
        <div class="openbar"></div>
        <div class="openbar-cap">Noto is hidden. The bar stays —<br>click it, or drop a file on it.</div>
      </div>`,
  };

  window.NotoScreens = S;
  window.NotoIcon = ic;
})();
