if (!Auth.require("Doctor")) { throw new Error("Doctor authentication required."); }
/* ==========================================================
   MediCare — Dashboard (مشترك): sidebar drawer + Modal
   ========================================================== */

(() => {
  /* ---------- Sidebar drawer (موبايل وتابلت) ---------- */
  const sidebar = document.getElementById("sidebar");
  const overlay = document.getElementById("sidebarOverlay");
  const menuBtn = document.getElementById("menuBtn");

  function setSidebar(open) {
    if (!sidebar) return;
    sidebar.classList.toggle("is-open", open);
    overlay?.classList.toggle("is-open", open);
    menuBtn?.setAttribute("aria-expanded", open);
  }

  menuBtn?.addEventListener("click", () => setSidebar(!sidebar.classList.contains("is-open")));
  overlay?.addEventListener("click", () => setSidebar(false));
  sidebar?.addEventListener("click", (e) => { if (e.target.closest("[data-nav]")) setSidebar(false); });
  document.addEventListener("keydown", (e) => { if (e.key === "Escape") setSidebar(false); });
  window.matchMedia("(min-width: 1024px)").addEventListener("change", (e) => { if (e.matches) setSidebar(false); });

  /* ---------- Modal (<dialog id="modal">) ----------
     Modal.open({ title, subtitle, body, footer })  ← body و footer HTML strings
     أي عنصر جواه data-modal-close بيقفل المودال */
  const dialog = document.getElementById("modal");

  window.Modal = {
    el: dialog,

    open({ title = "", subtitle = "", body = "", footer = "" }) {
      if (!dialog) return;
      dialog.innerHTML = `
        <div class="modal__head">
          <div><h3 id="modalTitle">${title}</h3>${subtitle ? `<small>${subtitle}</small>` : ""}</div>
          <button type="button" class="modal__close" data-modal-close aria-label="Close">&times;</button>
        </div>
        <div class="modal__body">${body}</div>
        ${footer ? `<div class="modal__foot">${footer}</div>` : ""}`;
      if (!dialog.open) dialog.showModal();
    },

    close() { dialog?.open && dialog.close(); },
  };

  dialog?.addEventListener("click", (e) => {
    // الضغط على الخلفية أو على زرار الإغلاق
    if (e.target === dialog || e.target.closest("[data-modal-close]")) Modal.close();
  });
})();