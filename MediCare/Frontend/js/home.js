/* ==========================================================
   MediCare — Home (متربط بالـ API)
   GET /api/specializations   (عام)
   GET /api/doctors           (متاح للزوار بدون تسجيل دخول)
   لا يتم عرض أطباء أو تخصصات تجريبية؛ كل النتائج من الـ API فقط.
   ========================================================== */

(() => {
  const $ = (id) => document.getElementById(id);
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const asUtc = (s) => (/Z$|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);

  /* ==========================================================
     أيقونات الأقسام (بنختار حسب اسم التخصص)
     ========================================================== */
  const ICONS = {
    heart: '<path d="M20.8 4.6a5.5 5.5 0 0 0-7.8 0L12 5.7l-1-1.1a5.5 5.5 0 0 0-7.8 7.8l1 1.1L12 21l7.8-7.5 1-1.1a5.5 5.5 0 0 0 0-7.8z"/>',
    plus: '<circle cx="12" cy="12" r="9"/><path d="M12 8v8M8 12h8"/>',
    user: '<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>',
    pulse: '<path d="M22 12h-4l-3 9L9 3l-3 9H2"/>',
    bulb: '<path d="M9 18h6M10 22h4M12 2a7 7 0 0 0-4 12.7c.6.5 1 1.2 1 2V17h6v-.3c0-.8.4-1.5 1-2A7 7 0 0 0 12 2z"/>',
    steth: '<path d="M6 3v6a4 4 0 0 0 8 0V3"/><path d="M10 13v2a5 5 0 0 0 10 0v-2"/><circle cx="20" cy="11" r="2"/>',
    eye: '<path d="M1 12s4-7 11-7 11 7 11 7-4 7-11 7S1 12 1 12z"/><circle cx="12" cy="12" r="3"/>',
    tooth: '<path d="M7 3c-2 0-4 2-3.5 5C4 11 5 13 5.5 16c.3 2 .7 5 2 5s1.5-3 2.5-5c.5-1 1.2-1 1.7 0 1 2 1 5 2.3 5s1.7-3 2-5c.5-3 1.5-5 2-8C19 5 17 3 15 3c-1.5 0-2 1-3 1S8.500 3 7 3z"/>',
  };

  function iconFor(name) {
    const n = name.toLowerCase();
    if (n.includes("cardi")) return "heart";
    if (n.includes("derm")) return "plus";
    if (n.includes("pedi")) return "user";
    if (n.includes("ortho")) return "pulse";
    if (n.includes("neuro")) return "bulb";
    if (n.includes("ophth") || n.includes("eye")) return "eye";
    if (n.includes("dent")) return "tooth";
    return "steth";
  }

  /* ==========================================================
     الحالة
     ========================================================== */
  let specs = [];
  let doctors = [];
  let totalDoctors = 0;
  let notice = "";           // رسالة فوق كروت الدكاترة

  function renderDirectoryStats() {
    const doctorCount = $("statDoctorCount");
    const specialtyCount = $("statSpecialtyCount");
    if (doctorCount) doctorCount.textContent = totalDoctors.toLocaleString("en-US");
    if (specialtyCount) specialtyCount.textContent = specs.length.toLocaleString("en-US");
  }

  /* ==========================================================
     Reveal on scroll للعناصر اللي بتتعمل بالـ JS
     ========================================================== */
  const revealObserver = "IntersectionObserver" in window
    ? new IntersectionObserver((entries) => {
        entries.forEach((e) => {
          if (e.isIntersecting) { e.target.classList.add("is-visible"); revealObserver.unobserve(e.target); }
        });
      }, { threshold: 0.12, rootMargin: "0px 0px -40px 0px" })
    : null;

  function revealIn(root) {
    root.querySelectorAll("[data-reveal]").forEach((el) =>
      revealObserver ? revealObserver.observe(el) : el.classList.add("is-visible")
    );
  }

  /* ==========================================================
     Navbar: لو المستخدم مسجّل دخول
     ========================================================== */
  function swapNavForUser() {
    const user = Auth.user();
    if (!user) return;

    const role = user.roles[0];
    const html = `
      <a href="${Auth.homeUrl(role)}" class="btn btn--primary">My Dashboard</a>
      <button type="button" class="btn btn--outline" data-signout>Sign out</button>`;

    document.querySelectorAll(".navbar__actions, .nav-mobile-actions").forEach((box) => { box.innerHTML = html; });
    document.querySelectorAll("[data-signout]").forEach((b) => b.addEventListener("click", Auth.logout));
  }

  /* ==========================================================
     Departments
     ========================================================== */
  const deptGrid = $("deptGrid");
  const specialtySelect = $("s-specialty");

  function renderSpecs() {
    if (!specs.length) {
      deptGrid.innerHTML = `<div class="empty"><p>Departments could not be loaded from the clinic server. Please try again later.</p></div>`;
      return;
    }

    deptGrid.innerHTML = specs.map((d, i) => `
      <button type="button" class="dept card" data-dept="${esc(d.id)}" data-reveal style="--delay: ${(i % 4) * 0.08}s">
        <span class="dept__icon">
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${ICONS[iconFor(d.name)]}</svg>
        </span>
        <h3>${esc(d.name)}</h3>
        <p>${esc(d.description || "")}</p>
        <span class="dept__link">${d.count ? `${d.count} Specialists` : "View specialists"} <i>&rarr;</i></span>
      </button>`).join("");

    specialtySelect.innerHTML = '<option value="">All Specialties</option>' +
      specs.map((d) => `<option value="${esc(d.id)}">${esc(d.name)}</option>`).join("");

    revealIn(deptGrid);
  }

  deptGrid.addEventListener("click", (e) => {
    const card = e.target.closest("[data-dept]");
    if (!card) return;
    specialtySelect.value = card.dataset.dept;
    applyFilters(true);
  });

  /* ==========================================================
     Doctors
     ========================================================== */
  const docGrid = $("docGrid");
  const note = $("resultsNote");
  const searchForm = $("searchForm");

  const initials = (name) =>
    name.replace(/^dr\.?\s*/i, "").split(/[\s,]+/).filter(Boolean).slice(0, 2).map((w) => w[0]).join("").toUpperCase();

  function slotLabel(d) {
    if (!d.nextAvailableStartUtc) return "No slots";

    const when = new Date(asUtc(d.nextAvailableStartUtc));
    const day = (x) => new Date(x.getFullYear(), x.getMonth(), x.getDate());
    const diff = Math.round((day(when) - day(new Date())) / 86400000);

    if (diff <= 0) return "Today";
    if (diff === 1) return "Tomorrow";
    return when.toLocaleDateString("en-US", { month: "short", day: "numeric" });
  }

  function bookHref(d) {
    if (Auth.hasRole("Patient") && d.doctorProfileId) return `patient/Book-appointment.html?doctor=${d.doctorProfileId}`;
    return "login.html";
  }

  function doctorCard(d, i) {
    const slot = slotLabel(d);
    const cls = slot === "Today" ? "slot--today" : slot === "Tomorrow" ? "slot--tomorrow" : "";
    const bio = d.bio && d.bio.length > 150 ? `${d.bio.slice(0, 147)}...` : d.bio || "";

    return `
      <div class="doc-slot" data-reveal style="--delay: ${(i % 3) * 0.1}s">
        <article class="doc-card card">
          <div class="doc-card__top">
            <span class="avatar">${esc(initials(d.fullName))}</span>
            <div>
              <span class="badge">${esc(d.specializations[0] || "General")}</span>
              <h3>${esc(d.fullName)}</h3>
            </div>
          </div>
          <p>${esc(bio)}</p>
          <dl class="doc-meta">
            <div><dt>${d.city ? "City" : "Slot"}</dt><dd>${esc(d.city || `${d.slotMinutes} min`)}</dd></div>
            <div><dt>Consultation</dt><dd class="price">${Number(d.consultationFee).toLocaleString("en-US")}</dd></div>
            <div><dt>Next Slot</dt><dd class="${cls}">${esc(slot)}</dd></div>
          </dl>
          <a href="${bookHref(d)}" class="btn btn--primary btn--block">Book Appointment</a>
        </article>
      </div>`;
  }

  const toIsoDate = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;

  function getFilters() {
    const dayChoice = $("s-day").value;
    let availableOn = "";
    if (dayChoice === "Today") availableOn = toIsoDate(new Date());
    if (dayChoice === "Tomorrow") { const t = new Date(); t.setDate(t.getDate() + 1); availableOn = toIsoDate(t); }

    return { q: $("s-q").value.trim(), specialty: specialtySelect.value, day: dayChoice, availableOn };
  }

  async function loadDoctors() {
    const f = getFilters();
    docGrid.setAttribute("aria-busy", "true");

    try {
      const page = await Api.get("/api/doctors", {
        Keyword: f.q,
        SpecializationId: f.specialty,
        AvailableOn: f.availableOn,
        PageNumber: 1,
        PageSize: 6,
      });
      doctors = page.items || [];
      totalDoctors = Number(page.totalCount || 0);
      notice = (f.q || f.specialty || f.day) ? `Showing ${doctors.length} of ${page.totalCount} physicians` : "";
    } catch (err) {
      doctors = [];
      totalDoctors = 0;
      notice = "Live physician data is temporarily unavailable. Please try again later.";
    }

    docGrid.removeAttribute("aria-busy");
    renderDirectoryStats();
    renderDoctors();
  }

  function renderDoctors() {
    note.textContent = notice;

    if (!doctors.length) {
      docGrid.innerHTML = `
        <div class="empty">
          <p>No physicians match your search. Try another specialty or clear the filters.</p>
          <button type="button" class="btn btn--primary" data-clear>Clear Filters</button>
        </div>`;
      return;
    }

    docGrid.innerHTML = doctors.map(doctorCard).join("");
    revealIn(docGrid);
    if (!reduceMotion) enableTilt();
  }

  function applyFilters(scroll) {
    loadDoctors();
    if (scroll) $("doctors").scrollIntoView({ behavior: "smooth", block: "start" });
  }

  function clearFilters() {
    searchForm.reset();
    loadDoctors();
  }

  searchForm.addEventListener("submit", (e) => { e.preventDefault(); applyFilters(true); });
  $("showAll").addEventListener("click", clearFilters);
  docGrid.addEventListener("click", (e) => { if (e.target.closest("[data-clear]")) clearFilters(); });

  /* ---------- Tilt خفيف على كروت الدكاترة (للماوس بس) ---------- */
  function enableTilt() {
    docGrid.querySelectorAll(".doc-card").forEach((card) => {
      card.addEventListener("pointermove", (e) => {
        if (e.pointerType !== "mouse") return;
        const r = card.getBoundingClientRect();
        const x = (e.clientX - r.left) / r.width - 0.5;
        const y = (e.clientY - r.top) / r.height - 0.5;
        card.style.setProperty("--ry", `${x * 8}deg`);
        card.style.setProperty("--rx", `${-y * 8}deg`);
      });
      card.addEventListener("pointerleave", () => {
        card.style.setProperty("--rx", "0deg");
        card.style.setProperty("--ry", "0deg");
      });
    });
  }

  /* ==========================================================
     التحميل الأولي
     ========================================================== */
  async function init() {
    swapNavForUser();

    try {
      specs = await Api.get("/api/specializations", null, { auth: false });
    } catch (_) {
      specs = [];
      notice = "Live clinic data is temporarily unavailable.";
    }

    renderSpecs();
    renderDirectoryStats();
    await loadDoctors();
  }

  init();

  /* ==========================================================
     Counters (الأرقام في الهيرو)
     ========================================================== */
  function countUp(el) {
    const target = parseFloat(el.dataset.count);
    const decimals = Number(el.dataset.decimals || 0);
    const suffix = el.dataset.suffix || "";
    const format = (n) => n.toFixed(decimals) + suffix;

    if (reduceMotion) { el.textContent = format(target); return; }

    const duration = 1600;
    const start = performance.now();

    function frame(now) {
      const t = Math.min((now - start) / duration, 1);
      el.textContent = format(target * (1 - Math.pow(1 - t, 3)));
      if (t < 1) requestAnimationFrame(frame);
    }
    requestAnimationFrame(frame);
  }

  if ("IntersectionObserver" in window) {
    const io = new IntersectionObserver((entries) => {
      entries.forEach((e) => {
        if (e.isIntersecting) { countUp(e.target); io.unobserve(e.target); }
      });
    }, { threshold: 0.6 });
    document.querySelectorAll("[data-count]").forEach((c) => io.observe(c));
  }
})();
