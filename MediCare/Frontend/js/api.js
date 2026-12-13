/* ==========================================================
   MediCare — Api + Auth (مشترك بين كل الصفحات)
   لازم يتحمّل بعد config.js:
     <script src="js/config.js"></script>
     <script src="js/api.js"></script>
   ========================================================== */

/* ---------- Auth: التوكن وبيانات المستخدم ---------- */
const Auth = (() => {
  const KEY = "medicare.auth";
  // جذر الموقع (الفولدر اللي فيه js/) بغض النظر إحنا في أنهي صفحة
  const ROOT = new URL("../", document.currentScript.src).href;

  const asUtc = (s) => (/Z$|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);

  function read() {
    for (const store of [localStorage, sessionStorage]) {
      try {
        const raw = store.getItem(KEY);
        if (raw) return JSON.parse(raw);
      } catch (_) { /* تجاهل */ }
    }
    return null;
  }

  function clear() {
    try { localStorage.removeItem(KEY); sessionStorage.removeItem(KEY); } catch (_) { /* تجاهل */ }
  }

  function session() {
    const s = read();
    if (!s) return null;
    if (new Date(asUtc(s.expiresAtUtc)) <= new Date()) { clear(); return null; }
    return s;
  }

  /* remember=true → localStorage (يفضل بعد قفل المتصفح) | false → sessionStorage */
  function save(loginResponse, remember) {
    clear();
    const data = {
      token: loginResponse.accessToken,
      expiresAtUtc: loginResponse.expiresAtUtc,
      user: loginResponse.user,
    };
    try { (remember ? localStorage : sessionStorage).setItem(KEY, JSON.stringify(data)); } catch (_) { /* تجاهل */ }
  }

  const token = () => session()?.token ?? null;
  const user = () => session()?.user ?? null;
  const hasRole = (role) => !!user()?.roles?.includes(role);

  function homeUrl(role) {
    return ROOT + ({
      Patient: "patient/Overview.html",
      Doctor: "doctor/dashboard.html",
      Admin: "admin/Analytics.html",
    }[role] ?? "index.html");
  }

  const loginUrl = () => ROOT + "login.html";

  /* حماية الصفحة: Auth.require("Doctor") في أول الصفحة */
  function require(...roles) {
    const u = user();
    if (!u) { location.replace(loginUrl()); return false; }
    if (roles.length && !roles.some((r) => u.roles.includes(r))) {
      location.replace(homeUrl(u.roles[0]));
      return false;
    }
    return true;
  }

  function logout() {
    clear();
    location.href = loginUrl();
  }

  return { ROOT, save, clear, token, user, hasRole, homeUrl, loginUrl, require, logout };
})();

/* ---------- Api: طلبات الـ HTTP ---------- */
const Api = (() => {
  const BASE = ((window.MEDICARE_CONFIG || {}).API_BASE || "https://localhost:7284").replace(/\/$/, "");

  class ApiError extends Error {
    constructor(status, message, errors = null) {
      super(message);
      this.status = status;
      this.errors = errors;       // { FieldName: ["msg"] } من ASP.NET لو فيه validation
    }
  }

  const DEFAULT_MESSAGES = {
    400: "Please check the information you entered.",
    401: "Your session has expired. Please sign in again.",
    403: "You don't have permission to do that.",
    404: "We couldn't find what you were looking for.",
    409: "This conflicts with existing data.",
    429: "Too many attempts. Please wait a minute and try again.",
  };

  async function request(path, { method = "GET", body, form, query, auth = true } = {}) {
    const url = new URL(BASE + path);
    if (query) {
      Object.entries(query).forEach(([k, v]) => {
        if (v !== undefined && v !== null && v !== "") url.searchParams.set(k, v);
      });
    }

    const headers = { Accept: "application/json" };
    const token = Auth.token();
    if (auth && token) headers.Authorization = `Bearer ${token}`;

    let payload;
    if (form) {
      payload = form;                               // FormData: المتصفح بيظبط الـ Content-Type
    } else if (body !== undefined) {
      headers["Content-Type"] = "application/json";
      payload = JSON.stringify(body);
    }

    let res;
    try {
      res = await fetch(url, { method, headers, body: payload });
    } catch (_) {
      throw new ApiError(0, "Can't reach the server. Make sure the API is running and API_BASE in js/config.js is correct.");
    }

    let data = null;
    const text = await res.text();
    if (text) { try { data = JSON.parse(text); } catch (_) { data = null; } }

    if (res.ok) return data;

    // الجلسة خلصت أثناء استخدام الموقع
    if (res.status === 401 && auth && token) {
      Auth.clear();
      if (!location.pathname.endsWith("login.html")) location.replace(Auth.loginUrl());
    }

    const errors = data?.errors && typeof data.errors === "object" ? data.errors : null;
    const firstFieldError = errors ? Object.values(errors).flat()[0] : null;
    const message = data?.message || firstFieldError || data?.detail
      || DEFAULT_MESSAGES[res.status]
      || (res.status >= 500 ? "Something went wrong on the server. Please try again." : "Request failed.");

    throw new ApiError(res.status, message, errors);
  }

  return {
    BASE,
    ApiError,
    request,
    get: (path, query, opts) => request(path, { ...opts, query }),
    post: (path, body, opts) => request(path, { ...opts, method: "POST", body }),
    put: (path, body, opts) => request(path, { ...opts, method: "PUT", body }),
    del: (path, opts) => request(path, { ...opts, method: "DELETE" }),
    postForm: (path, form, opts) => request(path, { ...opts, method: "POST", form }),
  };
})();

/* أي زرار أو لينك عليه data-signout بيمسح الجلسة ويرجّع لصفحة الدخول */
document.addEventListener("click", (e) => {
  if (e.target.closest("[data-signout]")) {
    e.preventDefault();
    Auth.logout();
  }
});

/* ---------- Shared in-app notification center (all authenticated roles) ---------- */
document.addEventListener("DOMContentLoaded", () => {
  if (!Auth.token() || document.getElementById("medicareNotificationCenter")) return;

  const host = document.createElement("div");
  host.id = "medicareNotificationCenter";
  host.innerHTML = `
    <button type="button" id="mcNotifyToggle" aria-expanded="false" style="position:fixed;right:22px;top:18px;z-index:10001;border:1px solid #dbe2ea;border-radius:999px;background:#fff;color:#1d3048;padding:10px 15px;font:600 13px Arial,sans-serif;box-shadow:0 4px 18px #15243a18;cursor:pointer">
      Notifications <span id="mcNotifyCount" style="display:none;margin-left:6px;border-radius:999px;background:#e85b48;color:#fff;padding:2px 7px;font-size:11px">0</span>
    </button>
    <section id="mcNotifyPanel" hidden style="position:fixed;right:22px;top:64px;z-index:10002;width:min(390px,calc(100vw - 32px));max-height:min(72vh,620px);overflow:auto;background:#fff;border:1px solid #dbe2ea;border-radius:14px;box-shadow:0 16px 48px #15243a28;color:#1d3048">
      <header style="display:flex;justify-content:space-between;align-items:center;padding:15px 16px;border-bottom:1px solid #edf0f4"><strong>Notifications</strong><button id="mcNotifyReadAll" type="button" style="border:0;background:none;color:#2876b8;cursor:pointer">Mark all read</button></header>
      <div id="mcNotifyItems" style="padding:8px 14px"><p style="color:#718096;font-size:13px">Loading notifications…</p></div>
      <details style="padding:12px 16px;border-top:1px solid #edf0f4">
        <summary style="cursor:pointer;font-weight:600;font-size:13px">Notification preferences</summary>
        <form id="mcNotifyPrefs" style="display:grid;gap:10px;padding-top:12px;font-size:13px">
          <label><input type="checkbox" name="emailEnabled"> Email notifications</label>
          <label><input type="checkbox" name="inAppEnabled"> In-app notifications</label>
          <label><input type="checkbox" name="smsEnabled"> SMS notifications</label>
          <label id="mcSmsConsentWrap" hidden><input type="checkbox" name="smsConsent"> I consent to receive SMS notifications</label>
          <small id="mcNotifyPhoneHint" style="color:#718096"></small>
          <button type="submit" style="border:0;border-radius:8px;background:#1d3048;color:#fff;padding:9px 12px;cursor:pointer">Save preferences</button>
        </form>
      </details>
    </section>`;
  document.body.appendChild(host);

  // Shared account-security panel: available to Patient, Doctor and Admin sessions.
  const securityHost = document.createElement("div");
  securityHost.id = "medicareAccountSecurity";
  securityHost.innerHTML = `
    <button type="button" id="mcSecurityToggle" aria-expanded="false" style="position:fixed;right:22px;top:68px;z-index:10001;border:1px solid #dbe2ea;border-radius:999px;background:#fff;color:#1d3048;padding:10px 15px;font:600 13px Arial,sans-serif;box-shadow:0 4px 18px #15243a18;cursor:pointer">Account Security</button>
    <section id="mcSecurityPanel" hidden style="position:fixed;right:22px;top:114px;z-index:10003;width:min(360px,calc(100vw - 32px));background:#fff;border:1px solid #dbe2ea;border-radius:14px;box-shadow:0 16px 48px #15243a28;color:#1d3048;padding:16px">
      <header style="display:flex;justify-content:space-between;align-items:center;margin-bottom:12px"><strong>Change password</strong><button type="button" id="mcSecurityClose" aria-label="Close" style="border:0;background:none;font-size:20px;cursor:pointer;color:#64748b">×</button></header>
      <form id="mcChangePasswordForm" style="display:grid;gap:10px">
        <label style="display:grid;gap:5px;font-size:12px;font-weight:600">Current password<input name="currentPassword" type="password" autocomplete="current-password" required style="box-sizing:border-box;width:100%;padding:10px;border:1px solid #cbd5e1;border-radius:8px"></label>
        <label style="display:grid;gap:5px;font-size:12px;font-weight:600">New password<input name="newPassword" type="password" autocomplete="new-password" minlength="10" maxlength="100" required style="box-sizing:border-box;width:100%;padding:10px;border:1px solid #cbd5e1;border-radius:8px"></label>
        <label style="display:grid;gap:5px;font-size:12px;font-weight:600">Confirm new password<input name="confirmNewPassword" type="password" autocomplete="new-password" minlength="10" maxlength="100" required style="box-sizing:border-box;width:100%;padding:10px;border:1px solid #cbd5e1;border-radius:8px"></label>
        <small style="color:#64748b">Use at least 10 characters. Your current password is required.</small>
        <p id="mcSecurityMessage" role="status" aria-live="polite" style="display:none;margin:0;font-size:12px"></p>
        <button type="submit" style="border:0;border-radius:8px;background:#1d3048;color:#fff;padding:10px 12px;font-weight:600;cursor:pointer">Update password</button>
      </form>
    </section>`;
  document.body.appendChild(securityHost);

  const $ = (id) => document.getElementById(id);
  const escape = (value) => String(value ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const panel = $("mcNotifyPanel"), toggle = $("mcNotifyToggle"), count = $("mcNotifyCount"), items = $("mcNotifyItems");

  const securityPanel = $("mcSecurityPanel");
  const securityToggle = $("mcSecurityToggle");
  const securityForm = $("mcChangePasswordForm");
  const securityMessage = $("mcSecurityMessage");
  securityToggle.addEventListener("click", () => {
    const opening = securityPanel.hidden;
    securityPanel.hidden = !opening;
    securityToggle.setAttribute("aria-expanded", String(opening));
    if (opening) { panel.hidden = true; toggle.setAttribute("aria-expanded", "false"); }
  });
  $("mcSecurityClose").addEventListener("click", () => {
    securityPanel.hidden = true;
    securityToggle.setAttribute("aria-expanded", "false");
  });
  securityForm.addEventListener("submit", async e => {
    e.preventDefault();
    const currentPassword = securityForm.elements.currentPassword.value;
    const newPassword = securityForm.elements.newPassword.value;
    const confirmNewPassword = securityForm.elements.confirmNewPassword.value;
    securityMessage.style.display = "block";
    securityMessage.style.color = "#b42318";
    if (newPassword.length < 10) { securityMessage.textContent = "The new password must contain at least 10 characters."; return; }
    if (newPassword !== confirmNewPassword) { securityMessage.textContent = "The new passwords do not match."; return; }
    if (currentPassword === newPassword) { securityMessage.textContent = "Choose a password different from your current password."; return; }
    const submit = securityForm.querySelector("button[type=submit]");
    submit.disabled = true;
    submit.textContent = "Updating…";
    try {
      await Api.post("/api/auth/change-password", { currentPassword, newPassword, confirmNewPassword });
      securityForm.reset();
      securityMessage.style.color = "#16794b";
      securityMessage.textContent = "Password updated successfully.";
    } catch (err) {
      securityMessage.textContent = err.message || "Unable to update password.";
    } finally {
      submit.disabled = false;
      submit.textContent = "Update password";
    }
  });

  async function refreshCount() {
    try {
      const result = await Api.get("/api/notifications/unread-count");
      const n = Number(result?.count ?? result?.Count ?? 0);
      count.textContent = n > 99 ? "99+" : String(n);
      count.style.display = n ? "inline-block" : "none";
    } catch (_) { /* notification UI must not block the rest of the portal */ }
  }

  async function loadNotifications() {
    items.innerHTML = '<p style="color:#718096;font-size:13px">Loading notifications…</p>';
    try {
      const result = await Api.get("/api/notifications", { page: 1, pageSize: 12 });
      const rows = Array.isArray(result) ? result : (result?.items || result?.Items || []);
      items.innerHTML = rows.length ? rows.map(n => `
        <article style="padding:11px 2px;border-bottom:1px solid #edf0f4;opacity:${n.isRead ? ".65" : "1"}">
          <div style="display:flex;justify-content:space-between;gap:10px"><strong style="font-size:13px">${escape(n.title)}</strong>${n.isRead ? "" : '<span style="width:7px;height:7px;flex:0 0 7px;border-radius:50%;background:#e85b48;margin-top:5px"></span>'}</div>
          <p style="font-size:12px;line-height:1.5;margin:5px 0;color:#526174">${escape(n.message)}</p>
          <div style="display:flex;justify-content:space-between;align-items:center"><small style="color:#8793a3">${n.createdAtUtc ? new Date(n.createdAtUtc).toLocaleString() : ""}</small>${n.isRead ? "" : `<button type="button" data-notify-read="${escape(n.id)}" style="border:0;background:none;color:#2876b8;font-size:12px;cursor:pointer">Mark read</button>`}</div>
        </article>`).join("") : '<p style="padding:18px 2px;color:#718096;font-size:13px">You have no notifications.</p>';
      await refreshCount();
    } catch (err) { items.innerHTML = `<p style="color:#b42318;font-size:13px">${escape(err.message)}</p>`; }
  }

  toggle.addEventListener("click", async () => {
    const opening = panel.hidden;
    panel.hidden = !opening;
    toggle.setAttribute("aria-expanded", String(opening));
    if (opening) {
      securityPanel.hidden = true;
      securityToggle.setAttribute("aria-expanded", "false");
      await loadNotifications();
    }
  });

  items.addEventListener("click", async e => {
    const btn = e.target.closest("[data-notify-read]");
    if (!btn) return;
    btn.disabled = true;
    try { await Api.post(`/api/notifications/${btn.dataset.notifyRead}/read`); await loadNotifications(); }
    catch (err) { btn.disabled = false; if (window.MediCare?.toast) MediCare.toast(err.message, "error"); }
  });

  $("mcNotifyReadAll").addEventListener("click", async () => {
    const btn = $("mcNotifyReadAll"); btn.disabled = true;
    try { await Api.post("/api/notifications/read-all"); await loadNotifications(); }
    catch (err) { if (window.MediCare?.toast) MediCare.toast(err.message, "error"); }
    finally { btn.disabled = false; }
  });

  const prefs = $("mcNotifyPrefs");
  prefs.addEventListener("change", () => {
    $("mcSmsConsentWrap").hidden = !prefs.elements.smsEnabled.checked;
  });
  prefs.closest("details").addEventListener("toggle", async e => {
    if (!e.target.open) return;
    try {
      const data = await Api.get("/api/notifications/preferences");
      prefs.elements.emailEnabled.checked = !!data.emailEnabled;
      prefs.elements.inAppEnabled.checked = !!data.inAppEnabled;
      prefs.elements.smsEnabled.checked = !!data.smsEnabled;
      $("mcSmsConsentWrap").hidden = !data.smsEnabled;
      prefs.elements.smsConsent.checked = !!data.smsConsentGiven;
      prefs.elements.smsEnabled.disabled = !data.hasPhoneNumber;
      $("mcNotifyPhoneHint").textContent = data.hasPhoneNumber ? "SMS will be sent to the phone number on your profile." : "Add a phone number to your profile before enabling SMS.";
    } catch (err) { if (window.MediCare?.toast) MediCare.toast(err.message, "error"); }
  });
  prefs.addEventListener("submit", async e => {
    e.preventDefault();
    const btn = prefs.querySelector("button[type=submit]"); btn.disabled = true;
    try {
      await Api.put("/api/notifications/preferences", {
        emailEnabled: prefs.elements.emailEnabled.checked,
        inAppEnabled: prefs.elements.inAppEnabled.checked,
        smsEnabled: prefs.elements.smsEnabled.checked,
        smsConsent: prefs.elements.smsEnabled.checked ? prefs.elements.smsConsent.checked : false
      });
      if (window.MediCare?.toast) MediCare.toast("Notification preferences saved.");
    } catch (err) { if (window.MediCare?.toast) MediCare.toast(err.message, "error"); }
    finally { btn.disabled = false; }
  });

  refreshCount();
});
