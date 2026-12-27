(() => {
  const S = window.NotoScreens, ic = window.NotoIcon;
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const mk = (html, cls = "") => Object.assign(document.createElement("div"), { className: "app " + cls, innerHTML: html });

  requestAnimationFrame(() => document.body.classList.add("loaded"));

  // ── hero: the drawer in the scene ──
  const scene = $(".drawer-scene");
  scene.append(mk(S.cards()));
  const stage = $("#stage"), screen = $("#screen"), heroKeys = $$("#heroKeys .key");
  let ticking = false;
  function scrub() {
    ticking = false;
    const r = stage.getBoundingClientRect();
    const span = stage.offsetHeight - innerHeight;
    const raw = Math.min(1, Math.max(0, -r.top / (span * .7)));
    const p = reduce ? 1 : raw < .22 ? 0 : Math.min(1, (raw - .22) / .5);
    screen.style.setProperty("--p", (1 - Math.pow(1 - p, 3)).toFixed(4));
    // the chord is "pressed" key by key just before the drawer moves
    heroKeys.forEach((k, i) => k.classList.toggle("on", raw > .04 + i * .045 && raw < .3));
  }
  addEventListener("scroll", () => { if (!ticking) { ticking = true; requestAnimationFrame(scrub); } }, { passive: true });
  addEventListener("resize", scrub);
  scrub();

  // ── new: the wide drawer, folders beside notes ──
  $("#wideShot").append(mk(S.wide()));

  // The newest release, so the page never names an old one. Without an answer it says what is written here.
  fetch("https://api.github.com/repos/mdsaif45/Noto/releases/latest").then((r) => (r.ok ? r.json() : null)).then((r) => {
    if (/^v\d+\.\d+\.\d+$/.test(r?.tag_name ?? "")) $$("[data-version]").forEach((e) => { e.textContent = r.tag_name; });
  }).catch(() => {});

  // ── features: one sticky drawer, screen follows the copy ──
  const device = $("#device"), label = $("#devLabel");
  const screens = {};
  $$(".feat").forEach((f) => {
    const k = f.dataset.show;
    screens[k] = mk(S[k]());
    device.append(screens[k]);
    f.append(mk(S[k](), "inline")); // small screens: each feature carries its own screen
  });
  screens.folders.classList.add("show");
  const io = new IntersectionObserver((es) => {
    es.forEach((e) => {
      if (!e.isIntersecting) return;
      $$(".feat").forEach((f) => f.classList.toggle("act", f === e.target));
      const k = e.target.dataset.show;
      Object.entries(screens).forEach(([n, el]) => el.classList.toggle("show", n === k));
      label.textContent = $(".fnum", e.target).textContent.replace(" / ", " — ");
    });
  }, { rootMargin: "-45% 0px -45% 0px" });
  $$(".feat").forEach((f) => io.observe(f));

  $$(".seg button").forEach((b) => b.addEventListener("click", () => {
    $$(".seg button").forEach((x) => x.setAttribute("aria-pressed", x === b));
    device.classList.toggle("dark", b.dataset.theme === "dark");
  }));

  // ── reveals ──
  const rv = new IntersectionObserver((es) => es.forEach((e) => {
    if (!e.isIntersecting) return;
    e.target.classList.add("in");
    rv.unobserve(e.target);
    if (e.target.id === "bigKeys") pressBig();
  }), { threshold: .2 });
  $$(".rv, #spectrum, #giant, #bigKeys").forEach((el) => rv.observe(el));

  function pressBig() {
    const ks = $$("#bigKeys .key");
    ks.forEach((k, i) => setTimeout(() => k.classList.add("on"), 300 + i * 160));
    setTimeout(() => ks.forEach((k) => k.classList.remove("on")), 1700);
  }

  // film plays itself while on screen
  const film = $(".reel video");
  new IntersectionObserver(([e]) => { if (e.isIntersecting && !reduce) film.play().catch(() => {}); else film.pause(); }, { threshold: .5 }).observe(film);

  // ── the page's own working drawer ──
  const live = $("#live"), tab = $("#edgeTab"), scrim = $("#scrim"), app = $("#liveApp");
  const KEY = "noto-landing-demo";
  const seed = {
    Welcome: [
      { c: "c1", t: "This drawer is real", b: "Click a card and type. It's saved in this browser only — like Noto, nothing leaves your machine." },
      { c: "c3", t: "In the app", b: "Ctrl+Alt+Win+Space shows it. Esc puts it away." },
      { c: "", t: "Try", b: "Make a folder, colour a card, then reload the page." },
    ],
    Groceries: [{ c: "c2", t: "Saturday", b: "Oranges, oat milk, coffee beans" }],
  };
  let data; try { data = JSON.parse(localStorage.getItem(KEY)) || seed; } catch { data = seed; }
  let folder = null;
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(data)); } catch {} };
  const esc = (s) => s.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
  const colours = ["", "c1", "c2", "c3", "c4", "c5", "c6"];

  function render() {
    if (!folder) {
      app.innerHTML = `
        <div class="a-head big"><span class="t"><span>Folders</span></span><button class="ib" data-close title="Hide (Esc)" aria-label="Hide">${ic("hide")}</button></div>
        <div class="a-body"><div class="list">${Object.keys(data).map((n) => `
          <button class="folder" data-open="${esc(n)}" style="border:0;background:none;font:inherit;color:inherit;text-align:left;width:100%;cursor:pointer"><span class="tile">${ic("folder")}</span><span class="nm">${esc(n)}<small>${data[n].length} ${data[n].length === 1 ? "note" : "notes"}</small></span><span class="go">${ic("hide")}</span></button>`).join("")}</div>
          <form data-newfolder style="margin-top:6px"><input class="input" style="width:100%;font:inherit;color:var(--tx)" placeholder="New folder name" aria-label="New folder name" maxlength="40"></form>
        </div>
        <div class="a-foot"><span>${ic("trash")} Recycle Bin</span><span class="mono" style="font-size:11px">demo</span></div>`;
    } else {
      app.innerHTML = `
        <div class="a-head"><button class="ib" data-back aria-label="Back to folders">${ic("back")}</button><span class="t"><span>${esc(folder)}</span></span><button class="ib" data-add aria-label="New note">${ic("plus")}</button></div>
        <div class="a-body" style="overflow:auto">${data[folder].map((n, i) => `
          <div class="card ${n.c}" data-i="${i}">
            <h4 contenteditable="plaintext-only" spellcheck="false" data-f="t" aria-label="Title">${esc(n.t)}</h4>
            <p contenteditable="plaintext-only" data-f="b" aria-label="Note" style="white-space:pre-wrap;outline:none">${esc(n.b)}</p>
            <div class="meta"><button class="ib" data-col aria-label="Colour" style="width:22px;height:22px">${ic("palette")}</button><button class="ib" data-del aria-label="Delete" style="width:22px;height:22px">${ic("trash")}</button></div>
          </div>`).join("") || `<p style="color:var(--tx2);padding:12px">Empty folder. Press + to add a note.</p>`}
        </div>
        <div class="a-foot"><span>${data[folder].length} notes</span><span>saved locally</span></div>`;
    }
  }
  app.addEventListener("click", (e) => {
    const t = e.target.closest("button"); if (!t) return;
    const card = t.closest(".card"), i = card && +card.dataset.i;
    if (t.dataset.open) { folder = t.dataset.open; render(); }
    else if (t.hasAttribute("data-back")) { folder = null; render(); }
    else if (t.hasAttribute("data-close")) toggle(false);
    else if (t.hasAttribute("data-add")) { data[folder].push({ c: "", t: "New note", b: "" }); save(); render(); $$(".card h4", app).pop()?.focus(); }
    else if (t.hasAttribute("data-del")) { data[folder].splice(i, 1); save(); render(); }
    else if (t.hasAttribute("data-col")) { const n = data[folder][i]; n.c = colours[(colours.indexOf(n.c) + 1) % colours.length]; save(); render(); }
  });
  app.addEventListener("input", (e) => {
    const f = e.target.dataset.f; if (!f) return;
    data[folder][+e.target.closest(".card").dataset.i][f] = e.target.textContent; save();
  });
  app.addEventListener("submit", (e) => {
    e.preventDefault();
    const v = $("input", e.target).value.trim();
    if (v && !data[v]) { data[v] = []; save(); folder = v; render(); }
  });

  function toggle(open = !live.classList.contains("open")) {
    live.classList.toggle("open", open);
    scrim.classList.toggle("on", open);
    live.setAttribute("aria-hidden", !open);
    tab.setAttribute("aria-expanded", open);
    if (open) { render(); setTimeout(() => $("button, input", app)?.focus(), 300); } else tab.focus();
  }
  tab.addEventListener("click", () => toggle());
  scrim.addEventListener("click", () => toggle(false));
  addEventListener("keydown", (e) => {
    const typing = e.target.closest?.("input, [contenteditable]");
    if (e.key === "Escape" && live.classList.contains("open")) toggle(false);
    else if (!typing && ((e.ctrlKey && e.altKey && e.code === "Space") || (!e.ctrlKey && !e.metaKey && !e.altKey && e.key.toLowerCase() === "n"))) { e.preventDefault(); toggle(); }
  });
})();
