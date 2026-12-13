/* ==========================================================
   MediCare — Login (متربط بالـ API الحقيقي)
   POST /api/auth/login  { email, password }
   ========================================================== */

(() => {
  const cfg = window.MEDICARE_CONFIG || {};
  const DEMO = cfg.DEMO_ACCOUNTS || {};

  // الرول المختار فوق = الرول المتوقع. السيرفر هو اللي بيحدد رول الحساب الحقيقي
  const ROLES = {
    patient: { label: "Patient", name: "a Patient", api: "Patient" },
    doctor: { label: "Doctor", name: "a Doctor", api: "Doctor" },
    admin: { label: "Admin", name: "an Administrator", api: "Admin" },
  };

  const DOCTOR_STATUS_MESSAGES = {
    PendingApproval: "Your application is still under review by the clinic administration. You'll be able to sign in once it is approved.",
    Rejected: "Your doctor application was not approved. Please contact the clinic administration.",
    Suspended: "Your doctor account is currently suspended. Please contact the clinic administration.",
  };

  const form = document.getElementById("loginForm");
  const card = document.getElementById("authCard");
  const emailEl = document.getElementById("email");
  const password = document.getElementById("password");
  const remember = document.getElementById("remember");
  const submitBtn = document.getElementById("submitBtn");
  const roleNote = document.getElementById("roleNote");
  const toggleBtn = document.getElementById("togglePassword");
  const alertBox = document.getElementById("formAlert");
  const tabs = document.querySelectorAll(".role-tab");

  const submitLabel = submitBtn.textContent.trim();
  let currentRole = "patient";

  // لو فيه جلسة شغالة، ادخلي على الداشبورد على طول
  const existing = Auth.user();
  if (existing) { location.replace(Auth.homeUrl(existing.roles[0])); return; }

  /* ---------- التنبيهات ---------- */
  function showAlert(message, type = "error", action) {
    alertBox.className = `form-alert${type === "ok" ? " form-alert--ok" : type === "info" ? " form-alert--info" : ""}`;
    alertBox.textContent = message;
    if (action) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.textContent = action.label;
      btn.addEventListener("click", action.run);
      alertBox.appendChild(btn);
    }
    alertBox.hidden = false;
  }

  const hideAlert = () => { alertBox.hidden = true; };

  function shake() {
    card.classList.remove("anim-shake");
    void card.offsetWidth;
    card.classList.add("anim-shake");
  }

  /* ---------- اختيار الرول ---------- */
  function setRole(role) {
    currentRole = role;
    tabs.forEach((tab) => {
      const active = tab.dataset.role === role;
      tab.classList.toggle("is-active", active);
      tab.setAttribute("aria-selected", active);
    });
    roleNote.textContent = ROLES[role].label;
    hideAlert();
  }

  tabs.forEach((tab) => tab.addEventListener("click", () => setRole(tab.dataset.role)));

  /* ---------- Demo access (بيظهر بس لو DEMO_ACCOUNTS متظبطة في config.js) ---------- */
  const hasDemo = Object.keys(DEMO).length > 0;

  document.querySelector(".auth-panel__label")?.toggleAttribute("hidden", !hasDemo);
  document.querySelector(".demo-list")?.toggleAttribute("hidden", !hasDemo);

  document.querySelectorAll("[data-demo]").forEach((btn) => {
    const account = DEMO[btn.dataset.demo];
    if (!account) { btn.hidden = true; return; }
    if (account.label) btn.firstChild.textContent = `${account.label} `;
    btn.addEventListener("click", () => {
      setRole(btn.dataset.demo);
      emailEl.value = account.email;
      password.value = account.password;
      form.requestSubmit();
    });
  });

  /* ---------- Show / hide password ---------- */
  toggleBtn.addEventListener("click", () => {
    const show = password.type === "password";
    password.type = show ? "text" : "password";
    toggleBtn.setAttribute("aria-pressed", show);
    toggleBtn.setAttribute("aria-label", show ? "Hide password" : "Show password");
    toggleBtn.querySelector(".eye-on").hidden = show;
    toggleBtn.querySelector(".eye-off").hidden = !show;
  });

  /* ---------- Submit ---------- */
  Validate.clearOnInput(form);

  function setLoading(on) {
    submitBtn.classList.toggle("is-loading", on);
    submitBtn.disabled = on;
    submitBtn.textContent = on ? "Signing in..." : submitLabel;
  }

  async function resendConfirmation() {
    try {
      await Api.post("/api/auth/resend-confirmation", { email: emailEl.value.trim() }, { auth: false });
      showAlert("If this account exists, a new confirmation email is on its way. Check your inbox.", "ok");
    } catch (err) {
      showAlert(err.message);
    }
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    hideAlert();

    const ok = [
      Validate.email(emailEl, "Enter a valid email address"),
      Validate.required(password, "Please enter your password"),
    ].every(Boolean);

    if (!ok) return shake();

    setLoading(true);

    try {
      const res = await Api.post(
        "/api/auth/login",
        { email: emailEl.value.trim(), password: password.value },
        { auth: false }
      );

      const user = res.user;
      const expected = ROLES[currentRole];

      if (!user.roles.includes(expected.api)) {
        setLoading(false);
        shake();
        showAlert(`This account is not registered as ${expected.name}. Choose the matching role above.`);
        return;
      }

      // دكتور لسه مستني الموافقة: مفيش جلسة بتتحفظ
      if (expected.api === "Doctor" && user.doctorApprovalStatus !== "Approved") {
        setLoading(false);
        showAlert(DOCTOR_STATUS_MESSAGES[user.doctorApprovalStatus] || DOCTOR_STATUS_MESSAGES.PendingApproval, "info");
        return;
      }

      Auth.save(res, remember.checked);

      submitBtn.classList.remove("is-loading");
      submitBtn.classList.add("is-success");
      submitBtn.innerHTML =
        '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path class="check-draw" d="M5 13l4 4L19 7"/></svg> Signed in';

      setTimeout(() => { location.href = Auth.homeUrl(expected.api); }, 700);
    } catch (err) {
      setLoading(false);
      shake();

      const needsConfirm = err.status === 403 && /confirm your email/i.test(err.message);
      showAlert(err.message, "error", needsConfirm ? { label: "Resend confirmation email", run: resendConfirmation } : null);
    }
  });

  setRole("patient");
})();
