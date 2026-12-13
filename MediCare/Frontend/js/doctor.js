/* ==========================================================
   MediCare — Doctor dashboard (متربط بالـ API)

   GET  /api/appointments/doctor/search     المواعيد (قايمة + كالندر)
   POST /api/appointments/{id}/confirm|reject
   GET  /api/doctors/me/patients/{id}/summary   حساسية وتاريخ المريض
   GET  /api/medical-records/patients/{id}      السجلات السابقة (History)
   GET  /api/doctors/me/profile                 رسوم الكشف والاسم
   GET/PUT /api/doctors/me/schedule             ساعات الشغل
   GET/POST/DELETE /api/doctors/me/time-off     الإجازات
   ========================================================== */

(() => {
  if (!Auth.require("Doctor")) return;
  const $ = (id) => document.getElementById(id);

  /* ---------- الحالة ---------- */
  const state = {
    appts: [],
    profile: null,
    schedule: null,       // { slotMinutes, availability[] }
    leaves: [],
    certificates: [],
    prescriptions: [],
    summaries: new Map(), // patientProfileId → summary (كاش)
  };

  let view = "list";
  let flashId = null;

  /* ==========================================================
     Helpers
     ========================================================== */
  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const asUtc = (s) => (/Z$|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);
  const toLocal = (utc) => new Date(asUtc(utc));
  const pad = (n) => String(n).padStart(2, "0");
  const isoDay = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
  const addDays = (d, n) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
  const startOfDay = (d) => new Date(d.getFullYear(), d.getMonth(), d.getDate());

  const fmtDate = (d) => d.toLocaleDateString("en-US", { month: "short", day: "numeric", year: "numeric" });
  const fmtShort = (d) => d.toLocaleDateString("en-US", { month: "short", day: "numeric" });
  const fmtDay = (d) => d.toLocaleDateString("en-US", { weekday: "short", month: "short", day: "numeric" });
  const fmtTime = (d) => d.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" });

  const startOf = (a) => toLocal(a.startUtc);
  const patientCode = (a) => `PT-${String(a.patientProfileId).slice(0, 8).toUpperCase()}`;
  const byId = (id) => state.appts.find((a) => a.id === id);
  const sortByTime = (a, b) => startOf(a) - startOf(b);

  const fail = (err) => MediCare.toast(err.message || "Something went wrong", "error");

  const DAY_NAMES = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
  const dayIndex = (v) => (typeof v === "number" ? v : DAY_NAMES.indexOf(v));
  const hhmm = (t) => String(t ?? "").slice(0, 5);

  function fmtRange(start, end) {
    const same = start.getFullYear() === end.getFullYear();
    if (isoDay(start) === isoDay(end)) return fmtDate(start);
    return same ? `${fmtShort(start)} – ${fmtShort(end)}, ${end.getFullYear()}` : `${fmtDate(start)} – ${fmtDate(end)}`;
  }

  /* حالة المواعيد اللي بتظهر في الـ queue */
  const isActive = (a) => a.status === "Pending" || a.status === "Confirmed";

  function allergyTags(patientProfileId) {
    const s = state.summaries.get(patientProfileId);
    if (s === undefined) return `<span class="cell-sub">Loading...</span>`;
    if (s === null) return `<span class="cell-sub">Unavailable</span>`;
    const list = s.allergies?.length ? s.allergies.map((a) => a.allergen) : ["None Recorded"];
    return `<span class="tag-list">${list.map((a) => `<span class="tag">${esc(a)}</span>`).join("")}</span>`;
  }

  /* ==========================================================
     التحميل
     ========================================================== */
  async function loadAll() {
    const today = startOfDay(new Date());
    const settle = (p) => p.then((v) => ({ ok: true, v }), (e) => ({ ok: false, e }));

    const [appts, profile, schedule, leaves] = await Promise.all([
      settle(Api.get("/api/appointments/doctor/search", { From: isoDay(addDays(today, -7)), To: isoDay(addDays(today, 90)), PageSize: 100 })),
      settle(Api.get("/api/doctors/me/profile")),
      settle(Api.get("/api/doctors/me/schedule")),
      settle(Api.get("/api/doctors/me/time-off")),
    ]);

    if (appts.ok) state.appts = appts.v.items || [];
    else { $("queueBody").innerHTML = `<tr><td colspan="5"><div class="empty-state">${esc(appts.e.message)}</div></td></tr>`; fail(appts.e); }

    if (profile.ok) state.profile = profile.v;
    if (schedule.ok) state.schedule = schedule.v;
    if (leaves.ok) state.leaves = leaves.v || [];

    renderProfile();
    renderAll();
    loadDoctorSpecializations();
    loadSummaries();
  }

  /* حساسية كل مريض: طلب واحد لكل مريض (بنكاشيه) */
  async function loadSummaries() {
    const ids = [...new Set(state.appts.filter(isActive).map((a) => a.patientProfileId))].filter((id) => !state.summaries.has(id));
    if (!ids.length) return;

    await Promise.all(ids.map(async (id) => {
      try { state.summaries.set(id, await Api.get(`/api/doctors/me/patients/${id}/summary`)); }
      catch (_) { state.summaries.set(id, null); }
    }));
    renderQueue();
  }

  /* ==========================================================
     Sidebar + Stats
     ========================================================== */
  function renderProfile() {
    const user = Auth.user();
    const name = state.profile?.fullName || user?.fullName || "Doctor";
    const spec = state.profile?.specializations?.[0]?.name || state.profile?.specializations?.[0]?.specializationName || "Physician";

    $("profileName").textContent = name;
    $("profileSub").textContent = state.profile?.city ? `${spec} \u2022 ${state.profile.city}` : spec;
    $("profileAvatar").textContent = name.replace(/^dr\.?\s*/i, "").split(/\s+/).slice(0, 2).map((w) => w[0]).join("").toUpperCase() || "DR";
    const form = $("doctorProfileForm");
    if (form && state.profile) {
      form.elements.fullName.value = state.profile.fullName || "";
      form.elements.phoneNumber.value = state.profile.phoneNumber || "";
      form.elements.city.value = state.profile.city || "";
      form.elements.bio.value = state.profile.bio || "";
      form.elements.consultationFee.value = state.profile.consultationFee ?? 0;
    }
  }

  // Specializations are assigned by the admin, so the doctor only sees their own (read-only).
  async function loadDoctorSpecializations() {
    const host = $("doctorSpecializations");
    if (!host) return;
    try {
      const current = state.profile
        ? (state.profile.specializations || [])
        : await Api.get("/api/doctors/me/profile").then(p => p.specializations || []);
      host.innerHTML = current.length
        ? current.map(x => `<span class="spec-chip">${esc(x.name)}</span>`).join("")
        : '<p class="cell-sub">No specializations assigned yet.</p>';
    } catch (err) { host.innerHTML = `<p class="cell-sub">${esc(err.message)}</p>`; }
  }

  const profileForm = $("doctorProfileForm");
  profileForm?.addEventListener("submit", async (e) => {
    e.preventDefault();
    const btn = profileForm.querySelector("button[type=submit]");
    // Doctors cannot change specializations; send the current ones unchanged.
    const specializationIds = (state.profile?.specializations || []).map(x => x.id);
    if (!specializationIds.length) return MediCare.toast("No specialization is assigned to your profile. Contact the admin.", "error");
    btn.disabled = true;
    try {
      state.profile = await Api.put("/api/doctors/me/profile", {
        fullName: profileForm.elements.fullName.value.trim(),
        phoneNumber: profileForm.elements.phoneNumber.value.trim(),
        city: profileForm.elements.city.value.trim(),
        bio: profileForm.elements.bio.value.trim(),
        consultationFee: Number(profileForm.elements.consultationFee.value),
        specializationIds
      });
      renderProfile();
      await loadDoctorSpecializations();
      MediCare.toast("Doctor profile updated successfully.");
    } catch (err) { fail(err); }
    finally { btn.disabled = false; }
  });

  function setStat(id, value) {
    const el = $(id);
    if (el.textContent === String(value)) return;
    el.textContent = value;
    el.classList.remove("bump");
    void el.offsetWidth;
    el.classList.add("bump");
  }

  function renderStats() {
    const today = isoDay(new Date());
    const weekAgo = startOfDay(addDays(new Date(), -6));

    setStat("statToday", state.appts.filter((a) => a.status === "Confirmed" && isoDay(startOf(a)) === today).length);

    const pending = state.appts.filter((a) => a.status === "Pending").length;
    setStat("statPending", pending);
    setStat("statCompleted", state.appts.filter((a) => a.status === "Completed" && startOf(a) >= weekAgo).length);
    $("statFee").textContent = state.profile ? Number(state.profile.consultationFee).toLocaleString("en-US") : "—";

    const badge = $("pendingBadge");
    badge.textContent = pending;
    badge.hidden = pending === 0;
  }

  /* ==========================================================
     Appointments: List
     ========================================================== */
  function actionsFor(a) {
    const history = `<button type="button" class="btn btn--outline btn--sm" data-action="history" data-id="${a.id}">History</button>`;

    if (a.status === "Confirmed") {
      const noShow = startOf(a) <= new Date()
        ? `<button type="button" class="btn btn--reject btn--sm" data-action="no-show" data-id="${a.id}">Mark No-show</button>`
        : "";
      return `${history}<a class="btn btn--primary btn--sm" href="exam.html?appt=${a.id}">Start Medical Visit &rarr;</a>
        <button type="button" class="btn btn--reject btn--sm" data-action="cancel" data-id="${a.id}">Cancel</button>${noShow}`;
    }
    return `${history}
      <button type="button" class="btn btn--success btn--sm" data-action="confirm" data-id="${a.id}">Confirm</button>
      <button type="button" class="btn btn--reject btn--sm" data-action="reject" data-id="${a.id}">Reject</button>
      <button type="button" class="btn btn--outline btn--sm" data-action="cancel" data-id="${a.id}">Cancel</button>`;
  }

  function renderQueue() {
    const rows = state.appts.filter(isActive).sort(sortByTime);
    const body = $("queueBody");

    if (!rows.length) {
      body.innerHTML = `<tr><td colspan="5"><div class="empty-state">No upcoming appointments in your queue.</div></td></tr>`;
      return;
    }

    body.innerHTML = rows.map((a) => {
      const d = startOf(a);
      const confirmed = a.status === "Confirmed";
      return `
        <tr data-row="${a.id}" class="${flashId === a.id ? "row-flash" : ""}">
          <td data-label="Patient"><span><span class="cell-main">${esc(a.patientName)}</span><span class="cell-sub">ID: ${patientCode(a)}</span></span></td>
          <td data-label="Date & Time"><span><span class="cell-main">${fmtDate(d)}</span><span class="cell-time">${fmtTime(d)}</span></span></td>
          <td data-label="Allergy">${allergyTags(a.patientProfileId)}</td>
          <td data-label="Status"><span class="pill ${confirmed ? "pill--success" : "pill--warning"}">${confirmed ? "Confirmed" : "Pending"}</span></td>
          <td data-label="Actions"><div class="actions">${actionsFor(a)}</div></td>
        </tr>`;
    }).join("");
  }

  /* ==========================================================
     Appointments: Weekly calendar
     ========================================================== */
  function dayNote(date) {
    const t = date.getTime();
    if (state.leaves.some((l) => t >= startOfDay(toLocal(l.startUtc)).getTime() && t <= toLocal(l.endUtc).getTime())) return "On Leave";

    const av = state.schedule?.availability?.find((x) => dayIndex(x.dayOfWeek) === date.getDay() && x.isActive);
    return av ? `Available (${hhmm(av.startTime)}–${hhmm(av.endTime)})` : "Off Duty";
  }

  function renderCalendar() {
    const today = startOfDay(new Date());
    const days = [-2, -1, 0, 1, 2].map((n) => addDays(today, n));
    $("calendarTitle").textContent = `Weekly Clinic Calendar (${fmtShort(days[0])} – ${fmtDate(days[4])})`;

    const label = { Pending: "Pending Approval", Confirmed: "Confirmed", Completed: "Completed", NoShow: "No Show" };
    const shown = ["Pending", "Confirmed", "Completed", "NoShow"];

    $("weekGrid").innerHTML = days.map((date) => {
      const isToday = isoDay(date) === isoDay(today);
      const items = state.appts.filter((a) => shown.includes(a.status) && isoDay(startOf(a)) === isoDay(date)).sort(sortByTime);

      const chips = items.map((a, i) => {
        const cls = isToday && a.status === "Confirmed" ? "chip--today" : `chip--${a.status === "NoShow" ? "pending" : a.status.toLowerCase()}`;
        return `
          <div class="chip ${cls}" style="animation-delay:${i * 0.06}s">
            <strong>${fmtTime(startOf(a))} &bull; ${esc(a.patientName)}</strong>
            ${label[a.status]}${a.reason ? ` &bull; ${esc(a.reason.slice(0, 40))}` : ""}
          </div>`;
      }).join("");

      return `
        <div class="day ${isToday ? "day--active" : ""}">
          <header>${fmtDay(date)}${isToday ? " (Active)" : ""}</header>
          ${chips || `<div class="day__empty">${dayNote(date)}</div>`}
        </div>`;
    }).join("");
  }

  function setView(next) {
    view = next;
    $("listView").hidden = view !== "list";
    $("calendarView").hidden = view !== "calendar";
    document.querySelectorAll(".seg-btn").forEach((b) => b.classList.toggle("is-active", b.dataset.view === view));
    if (view === "calendar") renderCalendar();
  }

  document.querySelectorAll(".seg-btn").forEach((btn) =>
    btn.addEventListener("click", () => { setView(btn.dataset.view); showSection("appointments"); })
  );

  /* ==========================================================
     Pending requests
     ========================================================== */
  function renderPending() {
    const list = $("pendingList");
    const rows = state.appts.filter((a) => a.status === "Pending").sort(sortByTime);

    if (!rows.length) {
      list.innerHTML = `<div class="empty-state">All caught up. No pending requests.</div>`;
      return;
    }

    list.innerHTML = rows.map((a) => {
      const s = state.summaries.get(a.patientProfileId);
      const allergies = s ? (s.allergies?.length ? s.allergies.map((x) => x.allergen).join(", ") : "None Recorded") : "—";
      return `
        <div class="request" data-row="${a.id}">
          <div>
            <h3>${esc(a.patientName)} <small>(${patientCode(a)})</small></h3>
            <p>Requested Slot: <span class="slot">${fmtDate(startOf(a))} at ${fmtTime(startOf(a))}</span> &bull;
               Allergies: <span class="allergy">${esc(allergies)}</span></p>
            ${a.reason ? `<p>Reason: ${esc(a.reason)}</p>` : ""}
          </div>
          <div class="actions">
            <button type="button" class="btn btn--primary btn--sm" data-action="confirm" data-id="${a.id}">Confirm Appointment</button>
            <button type="button" class="btn btn--reject btn--sm" data-action="reject" data-id="${a.id}">Reject</button>
            <button type="button" class="btn btn--outline btn--sm" data-action="cancel" data-id="${a.id}">Cancel</button>
          </div>
        </div>`;
    }).join("");
  }

  /* ==========================================================
     Actions: confirm / reject / history
     ========================================================== */
  function renderAll() {
    renderStats();
    renderQueue();
    renderPending();
    if (view === "calendar") renderCalendar();
  }

  async function confirmAppt(id, btn) {
    const a = byId(id);
    if (!a) return;
    btn.disabled = true;
    try {
      await Api.post(`/api/appointments/${id}/confirm`);
      a.status = "Confirmed";
      flashId = id;
      renderAll();
      flashId = null;
      MediCare.toast(`Appointment confirmed for ${a.patientName}`);
    } catch (err) {
      btn.disabled = false;
      fail(err);
    }
  }

  function askReject(id) {
    const a = byId(id);
    Modal.open({
      title: "Decline this request?",
      subtitle: `${esc(a.patientName)} \u2022 ${fmtDate(startOf(a))} at ${fmtTime(startOf(a))}`,
      body: `
        <p>The patient will be told this slot is no longer available. Please add a short reason.</p>
        <div class="field">
          <label class="field__label" for="rejectReason">Reason <span class="req">*</span></label>
          <textarea class="textarea" id="rejectReason" maxlength="300" placeholder="e.g., I'm not available at this time"></textarea>
          <span class="field__error"></span>
        </div>`,
      footer: `
        <button type="button" class="btn btn--outline" data-modal-close>Keep Request</button>
        <button type="button" class="btn btn--reject" data-action="reject-confirm" data-id="${id}">Yes, Decline</button>`,
    });
  }

  async function rejectAppt(id, btn) {
    const reason = $("rejectReason");
    if (!Validate.required(reason, "Please enter a reason")) return;

    btn.disabled = true;
    try {
      await Api.post(`/api/appointments/${id}/reject`, { reason: reason.value.trim() });
      const a = byId(id);
      a.status = "Rejected";
      Modal.close();
      renderAll();
      MediCare.toast(`Request from ${a.patientName} was declined`);
    } catch (err) {
      btn.disabled = false;
      fail(err);
    }
  }

  function askCancel(id) {
    const a = byId(id);
    if (!a) return;
    Modal.open({
      title: "Cancel this appointment?",
      subtitle: `${esc(a.patientName)} • ${fmtDate(startOf(a))} at ${fmtTime(startOf(a))}`,
      body: `
        <p>The patient will be notified that this appointment was cancelled. Please provide a reason.</p>
        <div class="field">
          <label class="field__label" for="doctorCancelReason">Cancellation reason <span class="req">*</span></label>
          <textarea class="textarea" id="doctorCancelReason" maxlength="300" placeholder="Explain why this appointment must be cancelled"></textarea>
          <span class="field__error"></span>
        </div>`,
      footer: `
        <button type="button" class="btn btn--outline" data-modal-close>Keep Appointment</button>
        <button type="button" class="btn btn--reject" data-action="cancel-confirm" data-id="${id}">Confirm Cancellation</button>`,
    });
  }

  async function cancelAppt(id, btn) {
    const reason = $("doctorCancelReason");
    if (!Validate.required(reason, "Please enter a cancellation reason")) return;
    if (reason.value.trim().length < 3) {
      reason.focus();
      MediCare.toast("Please enter at least 3 characters for the reason.", "error");
      return;
    }
    btn.disabled = true;
    try {
      await Api.post(`/api/appointments/${id}/cancel/doctor`, { reason: reason.value.trim() });
      const a = byId(id);
      if (a) {
        a.status = "Cancelled";
        a.cancellationReason = reason.value.trim();
      }
      Modal.close();
      renderAll();
      MediCare.toast("Appointment cancelled. The patient has been notified.");
    } catch (err) {
      btn.disabled = false;
      fail(err);
    }
  }

  async function showHistory(id) {
    const a = byId(id);
    Modal.open({ title: esc(a.patientName), subtitle: `ID ${patientCode(a)}`, body: `<p>Loading patient history...</p>`, footer: `<button type="button" class="btn btn--outline" data-modal-close>Close</button>` });

    try {
      const [summary, records] = await Promise.all([
        Api.get(`/api/doctors/me/patients/${a.patientProfileId}/summary`),
        Api.get(`/api/medical-records/patients/${a.patientProfileId}`, { Page: 1, PageSize: 5 }).catch(() => ({ items: [] })),
      ]);
      state.summaries.set(a.patientProfileId, summary);

      const items = records.items || [];
      const recs = items.length
        ? items.map((r) => `
            <div class="record">
              <header>${esc(r.diagnosis)} <span>${fmtDate(toLocal(r.createdAtUtc))}</span></header>
              <p>Dr. ${esc(String(r.doctorName).replace(/^dr\.?\s*/i, ""))}</p>
            </div>`).join("")
        : `<p>No prior medical records on file.</p>`;

      const allergies = summary.allergies?.length
        ? `<span class="tag-list">${summary.allergies.map((x) => `<span class="tag">${esc(x.allergen)}${x.reaction ? ` (${esc(x.reaction)})` : ""}</span>`).join("")}</span>`
        : `<span class="tag-list"><span class="tag">None Recorded</span></span>`;

      Modal.open({
        title: esc(summary.fullName),
        subtitle: `${summary.age != null ? `${summary.age} yrs \u2022 ` : ""}${esc(summary.gender || "")} \u2022 ID ${patientCode(a)}`,
        body: `
          <div class="kv"><h4>Allergies</h4>${allergies}</div>
          <div class="kv"><h4>Medical History</h4><p>${esc(summary.medicalHistorySummary || "Not provided")}</p></div>
          <div class="kv"><h4>Prior Medical Records</h4>${recs}</div>`,
        footer: `<button type="button" class="btn btn--outline" data-modal-close>Close</button>`,
      });
      renderQueue();
    } catch (err) {
      Modal.close();
      fail(err);
    }
  }

  async function markNoShow(id, btn) {
    if (!confirm("Mark this confirmed appointment as No-show? The patient will be notified.")) return;
    btn.disabled = true;
    try {
      await Api.post(`/api/appointments/${id}/no-show`);
      MediCare.toast("Appointment marked as No-show.");
      await loadAll();
    } catch (err) { btn.disabled = false; fail(err); }
  }

  document.addEventListener("click", (e) => {
    const btn = e.target.closest("[data-action]");
    if (!btn) return;
    const { action, id } = btn.dataset;

    if (action === "confirm") confirmAppt(id, btn);
    else if (action === "reject") askReject(id);
    else if (action === "reject-confirm") rejectAppt(id, btn);
    else if (action === "cancel") askCancel(id);
    else if (action === "cancel-confirm") cancelAppt(id, btn);
    else if (action === "history") showHistory(id);
    else if (action === "no-show") markNoShow(id, btn);
  });

  /* ==========================================================
     Working hours  (GET/PUT /api/doctors/me/schedule)
     ========================================================== */
  const GROUPS = [
    { id: "sun", label: "Sunday", day: 0, from: "09:00", to: "17:00" },
    { id: "mon", label: "Monday", day: 1, from: "09:00", to: "17:00" },
    { id: "tue", label: "Tuesday", day: 2, from: "09:00", to: "17:00" },
    { id: "wed", label: "Wednesday", day: 3, from: "09:00", to: "17:00" },
    { id: "thu", label: "Thursday", day: 4, from: "10:00", to: "18:00" },
    { id: "fri", label: "Friday", day: 5, from: "10:00", to: "18:00" },
    { id: "sat", label: "Saturday", day: 6, from: "09:00", to: "13:00" },
  ];

  function renderHours() {
    const av = state.schedule?.availability || [];

    $("hoursList").innerHTML = GROUPS.map((g) => {
      const found = av.find((x) => dayIndex(x.dayOfWeek) === g.day);
      const enabled = !!found?.isActive;
      const from = found ? hhmm(found.startTime) : g.from;
      const to = found ? hhmm(found.endTime) : g.to;

      return `
        <div class="hours-row ${enabled ? "" : "is-off"}" data-hours="${g.id}" data-day="${g.day}">
          <label class="check"><input type="checkbox" data-hours-toggle ${enabled ? "checked" : ""}> ${esc(g.label)}</label>
          <div class="time-range">
            <input class="input" type="time" data-hours-from value="${from}" ${enabled ? "" : "disabled"} aria-label="${esc(g.label)} start time">
            <span>to</span>
            <input class="input" type="time" data-hours-to value="${to}" ${enabled ? "" : "disabled"} aria-label="${esc(g.label)} end time">
          </div>
        </div>`;
    }).join("");

    const slot = String(state.schedule?.slotMinutes || state.profile?.slotMinutes || 30);
    const sel = $("slotMinutes");
    if (![...sel.options].some((o) => o.value === slot)) sel.add(new Option(`${slot} minutes`, slot));
    sel.value = slot;
  }

  $("hoursList").addEventListener("change", (e) => {
    const row = e.target.closest("[data-hours]");
    if (!row) return;
    row.classList.remove("has-error");

    if (e.target.matches("[data-hours-toggle]")) {
      const on = e.target.checked;
      row.classList.toggle("is-off", !on);
      row.querySelectorAll('input[type="time"]').forEach((t) => (t.disabled = !on));
    }
  });

  $("saveHours").addEventListener("click", async (e) => {
    const btn = e.currentTarget;
    const availability = [];
    let valid = true;

    document.querySelectorAll("[data-hours]").forEach((row) => {
      const day = Number(row.dataset.day);
      const enabled = row.querySelector("[data-hours-toggle]").checked;
      const from = row.querySelector("[data-hours-from]").value;
      const to = row.querySelector("[data-hours-to]").value;

      if (!enabled) { row.classList.remove("has-error"); return; }
      if (!from || !to || from >= to) { row.classList.add("has-error"); valid = false; return; }
      row.classList.remove("has-error");

      // Keep existing break values because this screen does not provide break editors.
      const previous = (state.schedule?.availability || []).find((x) => dayIndex(x.dayOfWeek) === day);
      availability.push({
        dayOfWeek: day,
        startTime: `${from}:00`,
        endTime: `${to}:00`,
        breakStart: previous?.breakStart ?? null,
        breakEnd: previous?.breakEnd ?? null,
        isActive: true
      });
    });

    if (!valid) return MediCare.toast("End time must be later than start time", "error");
    if (!availability.length) return MediCare.toast("Choose at least one working day", "error");

    btn.disabled = true;
    try {
      await Api.put("/api/doctors/me/schedule", { slotMinutes: Number($("slotMinutes").value), availability });
      state.schedule = await Api.get("/api/doctors/me/schedule");
      renderHours();
      renderCalendar();
      MediCare.toast("Schedule settings saved");
    } catch (err) {
      fail(err);
    } finally {
      btn.disabled = false;
    }
  });

  /* ==========================================================
     Leave blocks  (GET/POST/DELETE /api/doctors/me/time-off)
     ========================================================== */
  function renderLeaves() {
    const list = $("leaveList");
    const items = [...state.leaves].sort((a, b) => toLocal(a.startUtc) - toLocal(b.startUtc));

    if (!items.length) {
      list.innerHTML = `<div class="empty-state">No leave blocks scheduled.</div>`;
      return;
    }

    list.innerHTML = items.map((l) => {
      const start = toLocal(l.startUtc);
      const end = toLocal(l.endUtc);
      const past = end < new Date();
      return `
        <div class="leave-item" data-leave="${l.id}">
          <div><strong>${fmtRange(start, end)}</strong><small>${esc(l.reason || "No reason given")}</small></div>
          <div class="leave-item__side">
            <span class="pill pill--info">${past ? "Past" : "Scheduled"}</span>
            <button type="button" class="link-danger" data-leave-remove="${l.id}">Remove</button>
          </div>
        </div>`;
    }).join("");
  }

  const leaveForm = $("leaveForm");
  Validate.clearOnInput(leaveForm);
  $("leaveStart").addEventListener("change", () => {
    $("leaveEnd").min = $("leaveStart").value || isoDay(new Date());
    if ($("leaveEnd").value < $("leaveStart").value) $("leaveEnd").value = $("leaveStart").value;
  });

  const localStart = (iso) => { const [y, m, d] = iso.split("-").map(Number); return new Date(y, m - 1, d, 0, 0, 0); };
  const localEnd = (iso) => { const [y, m, d] = iso.split("-").map(Number); return new Date(y, m - 1, d, 23, 59, 59); };
  // Date inputs must always start from the current local date, not a stale HTML literal.
  const todayLocal = isoDay(new Date());
  const defaultLeaveEnd = new Date();
  defaultLeaveEnd.setDate(defaultLeaveEnd.getDate() + 4);
  leaveForm.querySelector("#leaveStart").min = todayLocal;
  leaveForm.querySelector("#leaveStart").value = todayLocal;
  leaveForm.querySelector("#leaveEnd").min = todayLocal;
  leaveForm.querySelector("#leaveEnd").value = isoDay(defaultLeaveEnd);

  leaveForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    const start = $("leaveStart");
    const end = $("leaveEnd");
    const reason = $("leaveReason");

    let ok = Validate.required(start, "Choose a start date");
    ok = Validate.required(end, "Choose an end date") && ok;
    ok = Validate.required(reason, "Add a reason for this leave") && ok;

    if (ok && start.value < isoDay(new Date())) { Validate.setError(start, "Start date can't be in the past"); ok = false; }
    if (ok && end.value < start.value) { Validate.setError(end, "End date must be after start date"); ok = false; }
    if (!ok) return;

    const btn = leaveForm.querySelector('button[type="submit"]');
    btn.disabled = true;

    try {
      const res = await Api.post("/api/doctors/me/time-off", {
        startUtc: localStart(start.value).toISOString(),
        endUtc: localEnd(end.value).toISOString(),
        reason: reason.value.trim(),
      });

      state.leaves = await Api.get("/api/doctors/me/time-off");
      renderLeaves();
      renderCalendar();
      reason.value = "";

      const affected = res?.affectedAppointments || [];
      if (affected.length) {
        Modal.open({
          title: "Leave scheduled",
          subtitle: `${affected.length} appointment(s) overlap with this leave`,
          body: affected.map((x) => `
            <div class="record"><header>${esc(x.patientFullName)} <span>${esc(x.status)}</span></header>
            <p>${fmtDate(toLocal(x.startUtc))} at ${fmtTime(toLocal(x.startUtc))}</p></div>`).join("") +
            `<p>Please contact these patients or reschedule their visits.</p>`,
          footer: `<button type="button" class="btn btn--primary" data-modal-close>Got it</button>`,
        });
      } else {
        MediCare.toast("Leave block scheduled");
      }
    } catch (err) {
      fail(err);
    } finally {
      btn.disabled = false;
    }
  });

  $("leaveList").addEventListener("click", async (e) => {
    const btn = e.target.closest("[data-leave-remove]");
    if (!btn) return;

    btn.disabled = true;
    try {
      await Api.del(`/api/doctors/me/time-off/${btn.dataset.leaveRemove}`);
      btn.closest(".leave-item").classList.add("row-leave");
      setTimeout(() => {
        state.leaves = state.leaves.filter((l) => l.id !== btn.dataset.leaveRemove);
        renderLeaves();
        renderCalendar();
        MediCare.toast("Leave block removed");
      }, 350);
    } catch (err) {
      btn.disabled = false;
      fail(err);
    }
  });

  /* ==========================================================
     Doctor certificates: upload, list, download and delete
     ========================================================== */
  async function loadDoctorCertificates() {
    const host = $("doctorCertificatesList");
    if (!host) return;
    host.innerHTML = `<p class="cell-muted">Loading certificates...</p>`;
    try {
      const rows = await Api.get("/api/doctor-certificates/my");
      state.certificates = Array.isArray(rows) ? rows : (rows?.items || []);
      renderDoctorCertificates();
    } catch (err) {
      host.innerHTML = `<div class="empty-state">${esc(err.message)}</div>`;
    }
  }

  function renderDoctorCertificates() {
    const host = $("doctorCertificatesList");
    if (!host) return;
    if (!state.certificates.length) {
      host.innerHTML = `<div class="empty-state">No certificates uploaded yet.</div>`;
      return;
    }
    host.innerHTML = `<div style="display:grid;gap:12px">${state.certificates.map(c => {
      const status = String(c.reviewStatus || "Pending");
      const canDelete = status.toLowerCase() === "pending" || status.toLowerCase() === "rejected";
      return `<article class="card" style="padding:14px;display:flex;justify-content:space-between;align-items:center;gap:14px;flex-wrap:wrap">
        <div style="min-width:220px;flex:1">
          <strong>${esc(c.originalFileName || "Certificate")}</strong>
          <div class="cell-sub">${esc(c.certificateType || "Other")} · ${esc(status)} · ${c.uploadedAtUtc ? new Date(c.uploadedAtUtc).toLocaleDateString() : ""}</div>
          ${c.reviewNotes ? `<div class="cell-sub">Review notes: ${esc(c.reviewNotes)}</div>` : ""}
        </div>
        <div style="display:flex;gap:8px;flex-wrap:wrap">
          <button type="button" class="btn btn--outline btn--sm" data-cert-download="${esc(c.id)}">Download</button>
          ${canDelete ? `<button type="button" class="btn btn--outline btn--sm" data-cert-delete="${esc(c.id)}">Delete</button>` : ""}
        </div>
      </article>`;
    }).join("")}</div>`;
  }

  async function downloadDoctorCertificate(id) {
    const response = await fetch(`${Api.BASE}/api/doctor-certificates/${encodeURIComponent(id)}/download`, {
      headers: { Authorization: `Bearer ${Auth.token()}` }
    });
    if (!response.ok) {
      let message = `Download failed (${response.status})`;
      try { const data = await response.json(); message = data.message || message; } catch (_) {}
      throw new Error(message);
    }
    const blob = await response.blob();
    const disposition = response.headers.get("content-disposition") || "";
    const match = disposition.match(/filename\*?=(?:UTF-8''|\")?([^;\"]+)/i);
    const filename = match ? decodeURIComponent(match[1].replace(/\"/g, "")) : "doctor-certificate";
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a"); a.href = url; a.download = filename; document.body.appendChild(a); a.click(); a.remove();
    URL.revokeObjectURL(url);
  }

  /* ==========================================================
     Doctor prescription lifecycle: list, supersede, cancel
     ========================================================== */
  const prescriptionHost = $("doctorPrescriptionsList");

  function prescriptionItemsJson(items) {
    return JSON.stringify((items || []).map(item => ({
      medicationName: item.medicationName || "",
      dosage: item.dosage || "",
      frequency: item.frequency || "",
      durationDays: Number(item.durationDays || 1),
      instructions: item.instructions || null
    })), null, 2);
  }

  async function loadDoctorPrescriptions() {
    if (!prescriptionHost) return;
    prescriptionHost.textContent = "Loading prescriptions...";
    try {
      const result = await Api.get("/api/prescriptions/doctor", { page: 1, pageSize: 100 });
      state.prescriptions = Array.isArray(result) ? result : (result.items || []);
      renderDoctorPrescriptions();
    } catch (err) {
      prescriptionHost.innerHTML = `<p class="cell-sub">${esc(err.message || "Unable to load prescriptions.")}</p>`;
      fail(err);
    }
  }

  function renderDoctorPrescriptions() {
    if (!prescriptionHost) return;
    const rows = state.prescriptions || [];
    if (!rows.length) {
      prescriptionHost.innerHTML = '<div class="empty-state">No prescriptions have been issued yet.</div>';
      return;
    }
    prescriptionHost.innerHTML = `<div style="display:grid;gap:14px">${rows.map(p => {
      const status = String(p.status || "Unknown");
      const canManage = status.toLowerCase() === "active";
      return `<article class="card" style="padding:16px;border:1px solid var(--line,#e5e7eb);border-radius:12px">
        <div style="display:flex;justify-content:space-between;gap:12px;flex-wrap:wrap;align-items:start">
          <div><strong>${esc(p.patientName || "Patient")}</strong><div class="cell-sub">${fmtDate(new Date(asUtc(p.createdAtUtc)))} · Version ${esc(p.version ?? 1)}</div></div>
          <span class="badge">${esc(status)}</span>
        </div>
        <div style="margin:12px 0">${(p.items || []).map(i => `<div style="padding:8px 0;border-bottom:1px solid var(--line,#e5e7eb)"><strong>${esc(i.medicationName)}</strong> — ${esc(i.dosage)} · ${esc(i.frequency)} · ${esc(i.durationDays)} days${i.instructions ? `<div class="cell-sub">${esc(i.instructions)}</div>` : ""}</div>`).join("")}</div>
        ${p.instructions ? `<p class="cell-sub">${esc(p.instructions)}</p>` : ""}
        ${p.cancellationReason ? `<p class="cell-sub">Cancellation reason: ${esc(p.cancellationReason)}</p>` : ""}
        ${canManage ? `<div style="display:flex;gap:8px;flex-wrap:wrap;margin-top:12px">
          <button type="button" class="btn btn--outline btn--sm" data-rx-cancel="${esc(p.id)}">Cancel prescription</button>
          <button type="button" class="btn btn--primary btn--sm" data-rx-toggle="${esc(p.id)}">Create replacement</button>
        </div>
        <div data-rx-editor="${esc(p.id)}" hidden style="margin-top:14px;padding:14px;background:var(--surface-soft,#f8fafc);border-radius:10px">
          <p class="cell-sub">Edit the JSON below. Required fields per item: medicationName, dosage, frequency, durationDays (1–365), and optional instructions.</p>
          <label class="field__label" for="rxItems-${esc(p.id)}">Replacement medication items (JSON array)</label>
          <textarea class="input" id="rxItems-${esc(p.id)}" rows="8" style="width:100%;font-family:monospace">${esc(prescriptionItemsJson(p.items))}</textarea>
          <label class="field__label" for="rxInstructions-${esc(p.id)}">Prescription instructions</label>
          <textarea class="input" id="rxInstructions-${esc(p.id)}" rows="2" style="width:100%">${esc(p.instructions || "")}</textarea>
          <div style="display:flex;gap:8px;margin-top:10px"><button type="button" class="btn btn--primary btn--sm" data-rx-save="${esc(p.id)}">Save replacement</button><button type="button" class="btn btn--outline btn--sm" data-rx-toggle="${esc(p.id)}">Close</button></div>
        </div>` : ""}
      </article>`;
    }).join("")}</div>`;
  }

  if (prescriptionHost) prescriptionHost.addEventListener("click", async event => {
    const toggle = event.target.closest("[data-rx-toggle]");
    const cancel = event.target.closest("[data-rx-cancel]");
    const save = event.target.closest("[data-rx-save]");
    if (toggle) {
      const editor = prescriptionHost.querySelector(`[data-rx-editor="${CSS.escape(toggle.dataset.rxToggle)}"]`);
      if (editor) editor.hidden = !editor.hidden;
      return;
    }
    if (cancel) {
      const reason = prompt("Enter the reason for cancelling this prescription:");
      if (!reason || !reason.trim()) return;
      cancel.disabled = true;
      try {
        await Api.post(`/api/prescriptions/${encodeURIComponent(cancel.dataset.rxCancel)}/cancel`, { reason: reason.trim() });
        await loadDoctorPrescriptions();
        MediCare.toast("Prescription cancelled.");
      } catch (err) { fail(err); cancel.disabled = false; }
      return;
    }
    if (save) {
      const id = save.dataset.rxSave;
      const itemsField = $(`rxItems-${id}`);
      const instructionsField = $(`rxInstructions-${id}`);
      let items;
      try { items = JSON.parse(itemsField.value); }
      catch (_) { return MediCare.toast("Medication items must be valid JSON.", "error"); }
      if (!Array.isArray(items) || !items.length) return MediCare.toast("Add at least one medication item.", "error");
      const valid = items.every(x => x && String(x.medicationName || "").trim() && String(x.dosage || "").trim() && String(x.frequency || "").trim() && Number.isInteger(Number(x.durationDays)) && Number(x.durationDays) >= 1 && Number(x.durationDays) <= 365);
      if (!valid) return MediCare.toast("Each item needs medicationName, dosage, frequency and durationDays from 1 to 365.", "error");
      save.disabled = true;
      try {
        await Api.post(`/api/prescriptions/${encodeURIComponent(id)}/supersede`, {
          instructions: instructionsField.value.trim() || null,
          items: items.map(x => ({ medicationName: String(x.medicationName).trim(), dosage: String(x.dosage).trim(), frequency: String(x.frequency).trim(), durationDays: Number(x.durationDays), instructions: x.instructions ? String(x.instructions) : null }))
        });
        await loadDoctorPrescriptions();
        MediCare.toast("Replacement prescription created successfully.");
      } catch (err) { fail(err); save.disabled = false; }
    }
  });

  $("refreshDoctorPrescriptions")?.addEventListener("click", loadDoctorPrescriptions);

  const certificateForm = $("doctorCertificateForm");
  if (certificateForm) certificateForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const file = $("certificateFile").files?.[0];
    if (!file) return MediCare.toast("Choose a certificate file first.", "error");
    if (file.size > 10 * 1024 * 1024) return MediCare.toast("The certificate must be 10 MB or smaller.", "error");
    if (!["application/pdf", "image/jpeg", "image/png"].includes(file.type)) return MediCare.toast("Only PDF, JPEG, and PNG certificates are allowed.", "error");
    const button = $("certificateUploadBtn"); button.disabled = true;
    try {
      const form = new FormData();
      form.append("CertificateType", $("certificateType").value);
      form.append("File", file);
      await Api.postForm("/api/doctor-certificates", form);
      certificateForm.reset();
      await loadDoctorCertificates();
      MediCare.toast("Certificate uploaded successfully.");
    } catch (err) { fail(err); }
    finally { button.disabled = false; }
  });

  const certificateList = $("doctorCertificatesList");
  if (certificateList) certificateList.addEventListener("click", async (event) => {
    const download = event.target.closest("[data-cert-download]");
    const remove = event.target.closest("[data-cert-delete]");
    try {
      if (download) { download.disabled = true; await downloadDoctorCertificate(download.dataset.certDownload); }
      if (remove) {
        if (!confirm("Delete this certificate?")) return;
        remove.disabled = true;
        await Api.del(`/api/doctor-certificates/${encodeURIComponent(remove.dataset.certDelete)}`);
        await loadDoctorCertificates();
        MediCare.toast("Certificate deleted.");
      }
    } catch (err) {
      // Download managers (e.g. IDM) take the file over, which makes fetch fail even though the download works.
      let takenOver = false;
      if (download && (err instanceof TypeError || err?.name === "AbortError")) {
        try { await fetch(`${Api.BASE}/api/specializations`, { cache: "no-store" }); takenOver = true; } catch (_) { /* server is down */ }
      }
      if (!takenOver) fail(err);
      if (remove) remove.disabled = false;
    } finally {
      if (download) download.disabled = false;
    }
  });

  /* ==========================================================
     Sections navigation
     ========================================================== */
  const SECTIONS = ["appointments", "pending", "hours", "profile", "prescriptions", "certificates"];

  function showSection(name, updateHash = true) {
    if (!SECTIONS.includes(name)) name = "appointments";

    document.querySelectorAll("[data-section]").forEach((s) => {
      const on = s.dataset.section === name;
      s.hidden = !on;
      if (on) { s.style.animation = "none"; void s.offsetWidth; s.style.animation = ""; }
    });

    document.querySelectorAll(".side-link[data-nav]").forEach((l) => {
      const on = l.dataset.nav === name;
      l.classList.toggle("is-active", on);
      on ? l.setAttribute("aria-current", "page") : l.removeAttribute("aria-current");
    });

    if (updateHash && location.hash !== `#${name}`) history.replaceState(null, "", `#${name}`);
  }

  document.querySelectorAll("[data-nav]").forEach((btn) => btn.addEventListener("click", () => showSection(btn.dataset.nav)));
  window.addEventListener("hashchange", () => showSection(location.hash.slice(1), false));

  /* ==========================================================
     Init
     ========================================================== */
  $("queueBody").innerHTML = `<tr><td colspan="5"><div class="empty-state">Loading your appointments...</div></td></tr>`;
  setView("list");
  showSection(location.hash.slice(1), false);

  loadAll().then(() => { renderHours(); renderLeaves(); });
  loadDoctorCertificates();
  loadDoctorPrescriptions();
  renderHours();
  renderLeaves();
})();
