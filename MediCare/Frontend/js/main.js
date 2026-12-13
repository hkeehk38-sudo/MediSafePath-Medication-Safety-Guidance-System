/* ==========================================================
   MediCare — Main (navbar + scroll progress + toast)
   ========================================================== */

window.MediCare = window.MediCare || {};

(() => {
  const navbar = document.getElementById("navbar");
  const toggle = document.getElementById("navToggle");
  const links = document.getElementById("navLinks");
  const progress = document.getElementById("scrollProgress");

  /* ---------- Mobile menu ---------- */
  function setMenu(open) {
    links.classList.toggle("is-open", open);
    toggle.classList.toggle("is-open", open);
    toggle.setAttribute("aria-expanded", open);
  }

  if (toggle && links) {
    toggle.addEventListener("click", () => setMenu(!links.classList.contains("is-open")));
    links.querySelectorAll("a").forEach((a) => a.addEventListener("click", () => setMenu(false)));
    document.addEventListener("keydown", (e) => { if (e.key === "Escape") setMenu(false); });
    window.matchMedia("(min-width: 900px)").addEventListener("change", (e) => { if (e.matches) setMenu(false); });
  }

  /* ---------- Scroll: ظل النافبار + progress bar ---------- */
  let ticking = false;

  function onScroll() {
    const y = window.scrollY;
    const max = document.documentElement.scrollHeight - window.innerHeight;
    navbar?.classList.toggle("is-scrolled", y > 10);
    if (progress) progress.style.transform = `scaleX(${max > 0 ? y / max : 0})`;
    ticking = false;
  }

  window.addEventListener("scroll", () => {
    if (!ticking) { requestAnimationFrame(onScroll); ticking = true; }
  }, { passive: true });
  onScroll();

  /* ---------- Active link حسب السكشن اللي ظاهر ---------- */
  const navLinks = links ? [...links.querySelectorAll(".nav-link")] : [];
  const targets = navLinks
    .map((a) => ({ a, el: document.querySelector(a.getAttribute("href")) }))
    .filter((t) => t.el);

  if ("IntersectionObserver" in window && targets.length) {
    const spy = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (!entry.isIntersecting) return;
        navLinks.forEach((l) => l.classList.remove("is-active"));
        targets.find((t) => t.el === entry.target)?.a.classList.add("is-active");
      });
    }, { rootMargin: "-45% 0px -50% 0px" });

    targets.forEach((t) => spy.observe(t.el));
  }

  /* ---------- Toast (بنستخدمه من أي صفحة) ---------- */
  let toastTimer;

  window.MediCare.toast = (message, type) => {
    let el = document.querySelector(".toast");
    if (!el) {
      el = document.createElement("div");
      el.className = "toast";
      el.setAttribute("role", "status");
      document.body.appendChild(el);
    }
    el.textContent = message;
    el.classList.toggle("toast--error", type === "error");
    void el.offsetWidth;
    el.classList.add("is-show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove("is-show"), type === "error" ? 6000 : 3500);
  };
})();