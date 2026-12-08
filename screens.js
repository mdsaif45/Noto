// Noto's screens, drawn in HTML from the app's own layout (MainWindow.xaml, NoteRow.xaml)
// and theme tokens. Shared by the landing page and the film (reel/reel.html).
(function () {
  const ic = (n) => `<svg viewBox="0 0 16 16"><use href="#i-${n}"/></svg>`;
  const head = (title, back) => `
    <div class="a-head">
      ${back ? `<span class="ib">${ic("back")}</span>` : ""}
      <span class="t"><span>${title}</span>${back ? `<span style="color:var(--tx2)">${ic("down")}</span>` : ""}</span>
      <span class="ib">${ic("search")}</span><span class="ib">${ic("gear")}</span><span class="ib">${ic("pin")}</span>
    </div>`;
  const task = (t, done) => `<li class="${done ? "done" : ""}"><span class="box"></span><span class="tx">${t}</span></li>`;
  const foot = (left, right) => `<div class="a-foot"><span>${left}</span><span>${right}</span></div>`;

  const S = {
    folders: () => `
      ${head("Noto")}
      <div class="a-body">
        <div class="folder sel">${ic("folder")}<span class="nm">Work</span><span class="pin">${ic("pin")}</span><span class="ct">12</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Invoice service</span><span class="pin">${ic("pin")}</span><span class="ct">7</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Reading list</span><span class="ct">23</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Recipes</span><span class="ct">9</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Ideas</span><span class="ct">31</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Groceries</span><span class="ct">2</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Trip to Lisbon</span><span class="ct">5</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Snippets</span><span class="ct">18</span></div>
        <div class="folder">${ic("folder")}<span class="nm">Journal</span><span class="ct">64</span></div>
      </div>
      ${foot(`${ic("trash")} Recycle Bin`, ic("plus"))}`,

    cards: () => `
      ${head("Work", true)}
      <div class="a-body">
        <div class="card c1"><span class="pinned">${ic("pin")}</span><h4>Staging</h4><p>key <code class="ic">stg_4f9a…e21</code></p><p>VPN first, then <span class="lnk">dash.internal</span></p></div>
        <div class="card c3"><h4>Sprint 48</h4><ul>${task("Rounding rule — ask Priya")}${task("Invoice PDF footer", true)}${task("Retry queue on 503")}</ul></div>
        <div class="card"><h4>1:1 with Sam</h4><p>Wants the release notes earlier. Move review to Tuesdays?</p><span class="fold">3 lines hidden</span></div>
        <div class="card c2"><h4>Brand colours</h4><p>#FF6A4D<span class="swatch" style="background:#ff6a4d"></span> &nbsp;#E83A6E<span class="swatch" style="background:#e83a6e"></span></p></div>
        <div class="card c5"><h4>Call list</h4><ul><li class="bul">Dentist — Thu</li><li class="bul">Landlord re: boiler</li></ul></div>
      </div>
      ${foot("5 notes", ic("plus"))}`,

    editor: () => `
      ${head("Ideas", true)}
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
      ${foot("Markdown · saved", ic("plus"))}`,

    search: () => `
      <div class="a-head"><span class="ib">${ic("back")}</span><span class="t"><span>Search</span></span></div>
      <div class="a-body">
        <div class="input">${ic("search")}<b>invoice</b><span class="caret"></span></div>
        <div class="group-cap">4 notes</div>
        <div class="card c3"><h4><span class="mark">Invoice</span> PDF footer</h4><p>Company number and VAT go under the total…</p><div class="meta">${ic("folder")} Work</div></div>
        <div class="card"><h4>Retry policy</h4><p>…the <span class="mark">invoice</span> mail retries three times, then holds…</p><div class="meta">${ic("folder")} Invoice service</div></div>
        <div class="card c1"><h4>Freelance — March</h4><p>Send <span class="mark">invoice</span> #0312 to Marta by Friday.</p><div class="meta">${ic("folder")} Journal</div></div>
        <div class="card"><h4>Tax notes</h4><p>Keep every <span class="mark">invoice</span> for six years.</p><div class="meta">${ic("folder")} Ideas</div></div>
      </div>`,

    pictures: () => `
      ${head("Trip to Lisbon", true)}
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
      <div class="a-head"><span class="ib">${ic("back")}</span><span class="t"><span>Recycle Bin</span></span><span class="ib">${ic("more")}</span></div>
      <div class="a-body">
        <div class="group-cap">Deleted notes and folders stay here until you empty it.</div>
        <div>
          <div class="bin-row">${ic("folder")}<span class="nm">Old project<small>Folder · 14 notes · 3 days ago</small></span><span class="pill-btn">Restore</span></div>
          <div class="bin-row">${ic("trash")}<span class="nm">Draft — pricing page<small>From Work · yesterday</small></span><span class="pill-btn">Restore</span></div>
          <div class="bin-row">${ic("trash")}<span class="nm">Wi-Fi at the office<small>From Snippets · today</small></span><span class="pill-btn">Restore</span></div>
          <div class="bin-row">${ic("trash")}<span class="nm">Groceries (week 47)<small>From Groceries · today</small></span><span class="pill-btn">Restore</span></div>
        </div>
        <div class="set-title">Data</div>
        <div class="set-group">
          <div class="set-row"><span>Back up automatically<small>Last backup 14:15 · keeps 7</small></span><span class="rec">Every 15 min</span></div>
          <div class="set-row"><span>Export<small>Markdown files in a .zip</small></span><span class="pill-btn">Export…</span></div>
        </div>
      </div>`,

    settings: () => `
      <div class="a-head"><span class="ib">${ic("back")}</span><span class="t"><span>Settings</span></span></div>
      <div class="a-body">
        <div class="set-title">Shortcuts</div>
        <div class="set-group">
          <div class="set-row"><span>Show or hide Noto</span><span class="rec">Ctrl+Alt+Win+Space</span></div>
          <div class="set-row"><span>New note</span><span class="rec listen">Press a shortcut…</span></div>
          <div class="set-row"><span>Search</span><span class="rec">Ctrl+Shift+Win+F</span></div>
          <div class="set-row"><span>Ctrl+Enter hides Noto</span><span class="tog"></span></div>
        </div>
        <div class="set-title">Sidebar</div>
        <div class="set-group">
          <div class="set-row"><span>Side</span><span class="rec">Right</span></div>
          <div class="set-row"><span>Show at the screen edge<small>When the pointer rests there</small></span><span class="tog on"></span></div>
          <div class="set-row"><span>Open Bar</span><span class="rec">Hide when idle</span></div>
        </div>
        <div class="set-title">Appearance</div>
        <div class="set-group">
          <div class="set-row"><span>Theme</span><span class="rec">Use system setting</span></div>
          <div class="set-row"><span>Line height</span><span class="rec">Relaxed</span></div>
        </div>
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
