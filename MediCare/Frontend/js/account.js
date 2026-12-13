/* ==========================================================
   MediCare — Account pages (confirm-email / forgot-password / reset-password)
   لينكات الإيميل بتفتح:  /confirm-email?email=..&token=..  و  /reset-password?email=..&token=..
   التوكن بيتبعت للـ API زي ما هو (السيرفر هو اللي بيفكّه)
   ========================================================== */

(() => {
  const page = document.body.dataset.page;
  const $ = (id) => document.getElementById(id);
  const params = new URLSearchParams(location.search);
  const email = params.get("email") || "";
  const token = params.get("token") || "";

  function setAlert(message, type = "error") {
    const box = $("formAlert");
    if (!box) return;
    if (!message) { box.hidden = true; return; }
    box.className = `form-alert${type === "ok" ? " form-alert--ok" : ""}`;
    box.textContent = message;
    box.hidden = false;
  }

  function setState({ icon, tone, title, text }) {
    const iconEl = $("icon");
    if (iconEl) {
      iconEl.textContent = icon;
      iconEl.className = `account-card__icon${tone ? ` account-card__icon--${tone}` : ""}`;
    }
    if (title && $("title")) $("title").textContent = title;
    if (text !== undefined && $("text")) $("text").textContent = text;
  }

  function showActions(buttons) {
    const box = $("actions");
    box.innerHTML = "";
    buttons.forEach(({ label, href, onClick, primary }) => {
      const el = document.createElement(href ? "a" : "button");
      el.className = `btn ${primary ? "btn--primary" : "btn--outline"}`;
      el.textContent = label;
      if (href) el.href = href; else { el.type = "button"; el.addEventListener("click", () => onClick(el)); }
      box.appendChild(el);
    });
    box.hidden = false;
  }

  /* ---------- تأكيد الإيميل (بيتنفذ أوتوماتيك أول ما الصفحة تفتح) ---------- */
  async function confirmEmail() {
    if (!email || !token) {
      setState({ icon: "!", tone: "bad", title: "Invalid link", text: "This confirmation link is incomplete. Open the link from your email again." });
      showActions([{ label: "Go to Sign In", href: "login.html", primary: true }]);
      return;
    }

    try {
      await Api.post("/api/auth/confirm-email", { email, token }, { auth: false });
      setState({ icon: "\u2713", tone: "ok", title: "Email confirmed", text: "Your email address is confirmed. You can sign in now." });
      showActions([{ label: "Go to Sign In", href: "login.html", primary: true }]);
    } catch (err) {
      setState({
        icon: "!", tone: "bad", title: "Couldn't confirm your email",
        text: `${err.message} If you already confirmed it, you can sign in. Otherwise request a new link.`,
      });
      showActions([
        { label: "Send a new link", primary: false, onClick: resendConfirmation },
        { label: "Go to Sign In", href: "login.html", primary: true },
      ]);
    }
  }

  async function resendConfirmation(btn) {
    if (!email) { setAlert("We don't know which email to use. Sign in and choose 'Resend confirmation email'."); return; }
    btn.disabled = true;
    try {
      await Api.post("/api/auth/resend-confirmation", { email }, { auth: false });
      setAlert("If this account is waiting for confirmation, a new email is on its way.", "ok");
    } catch (err) {
      setAlert(err.message);
    }
    setTimeout(() => { btn.disabled = false; }, 15000);
  }

  /* ---------- نسيت الباسورد ---------- */
  function forgotPassword() {
    const form = $("forgotForm");
    const btn = $("submitBtn");
    const label = btn.textContent.trim();
    Validate.clearOnInput(form);

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      setAlert("");
      if (!Validate.email($("email"), "Enter a valid email address")) return;

      btn.classList.add("is-loading");
      btn.disabled = true;
      btn.textContent = "Sending...";
      try {
        await Api.post("/api/auth/forgot-password", { email: $("email").value.trim() }, { auth: false });
        setAlert("If an account exists for this email, a password reset link is on its way.", "ok");
      } catch (err) {
        setAlert(err.message);
      } finally {
        btn.classList.remove("is-loading");
        btn.disabled = false;
        btn.textContent = label;
      }
    });
  }

  /* ---------- إعادة تعيين الباسورد ---------- */
  function resetPassword() {
    const form = $("resetForm");
    const btn = $("submitBtn");
    const label = btn.textContent.trim();
    Validate.clearOnInput(form);

    if (!email || !token) {
      form.hidden = true;
      setState({ icon: "!", tone: "bad", title: "Invalid link", text: "This reset link is incomplete. Request a new one." });
      showActions([{ label: "Request a new link", href: "forgot-password.html", primary: true }]);
      return;
    }

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      setAlert("");

      const ok = [Validate.password($("pass")), Validate.matches($("confirm"), $("pass"))].every(Boolean);
      if (!ok) return;

      btn.classList.add("is-loading");
      btn.disabled = true;
      btn.textContent = "Saving...";
      try {
        await Api.post("/api/auth/reset-password", {
          email,
          token,
          newPassword: $("pass").value,
          confirmNewPassword: $("confirm").value,
        }, { auth: false });

        form.hidden = true;
        setState({ icon: "\u2713", tone: "ok", title: "Password updated", text: "Your password was changed. Sign in with your new password." });
        showActions([{ label: "Go to Sign In", href: "login.html", primary: true }]);
      } catch (err) {
        setAlert(err.message);
        btn.classList.remove("is-loading");
        btn.disabled = false;
        btn.textContent = label;
      }
    });
  }

  if (page === "confirm") confirmEmail();
  else if (page === "forgot") forgotPassword();
  else if (page === "reset") resetPassword();
})();
