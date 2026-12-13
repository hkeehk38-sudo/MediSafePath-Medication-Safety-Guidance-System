/* ==========================================================
   MediCare – Main.js
   Each page section only runs if its root element exists.
   ========================================================== */

/* ---------- Modal for patient/admin pages ----------
   The doctor pages get Modal from dashboard.js, which these pages don't load. */
function initPortalModal() {
    if (window.Modal) return;

    const style = document.createElement("style");
    style.textContent = `
      .portal-modal{width:min(560px,calc(100vw - 32px));max-height:calc(100vh - 48px);margin:auto;padding:0;border:0;border-radius:14px;background:#fff;color:#1d3048;box-shadow:0 16px 48px #15243a40;overflow:auto}
      .portal-modal::backdrop{background:rgba(29,48,72,.5)}
      .portal-modal .modal__head{display:flex;justify-content:space-between;align-items:flex-start;gap:12px;padding:20px 20px 12px;border-bottom:1px solid #e5e7eb}
      .portal-modal .modal__head small{color:#5b6b7c}
      .portal-modal .modal__close{border:0;background:none;font-size:22px;cursor:pointer;color:#5b6b7c}
      .portal-modal .modal__body{display:grid;grid-template-columns:minmax(0,1fr);gap:12px;padding:20px;overflow-wrap:anywhere}
      .portal-modal .btn{white-space:nowrap;overflow-wrap:normal}
      .portal-modal .modal__foot{display:flex;justify-content:flex-end;gap:8px;padding:0 20px 20px}`;
    document.head.appendChild(style);

    const dialog = document.createElement("dialog");
    dialog.className = "portal-modal";
    document.body.appendChild(dialog);

    window.Modal = {
        el: dialog,
        open({ title = "", subtitle = "", body = "", footer = "" }) {
            dialog.innerHTML = `
              <div class="modal__head">
                <div><h3>${title}</h3>${subtitle ? `<small>${subtitle}</small>` : ""}</div>
                <button type="button" class="modal__close" data-modal-close aria-label="Close">&times;</button>
              </div>
              <div class="modal__body">${body}</div>
              ${footer ? `<div class="modal__foot">${footer}</div>` : ""}`;
            if (!dialog.open) dialog.showModal();
        },
        close() { if (dialog.open) dialog.close(); },
    };

    dialog.addEventListener("click", e => {
        if (e.target === dialog || e.target.closest("[data-modal-close]")) window.Modal.close();
    });
}

document.addEventListener("DOMContentLoaded", () => {
    initPortalModal();
    const path = location.pathname.toLowerCase();
    if (path.includes("/patient/")) {
        if (!Auth.require("Patient")) return;
    } else if (path.includes("/admin/")) {
        if (!Auth.require("Admin")) return;
    }
    applyProfileToPage({ fullName: Auth.user()?.fullName || "Patient", age: "—", patientProfileId: null });
    if (path.includes("/patient/")) {
        Api.get("/api/patients/me").then(profile => {
            let age = "—";
            if (profile.dateOfBirth) {
                const dob = new Date(profile.dateOfBirth);
                const today = new Date();
                let years = today.getFullYear() - dob.getFullYear();
                if (today.getMonth() < dob.getMonth() || (today.getMonth() === dob.getMonth() && today.getDate() < dob.getDate())) years--;
                age = String(Math.max(0, years));
            }
            applyProfileToPage({ fullName: profile.fullName || "Patient", age, patientProfileId: profile.patientProfileId });
        }).catch(apiError);
    }
    initPatientOverview();
    initBooking();
    initMyAppointments();
    initMedicalHistory();
    initAllergies();
    initProfileSettings();
    initPatientReadOnlyLists();
    initExportButtons();
    initAnalytics();
    initDoctorManagement();
    initPatientManagement();
    initSpecialtyManagement();
    initAllAppointments();
    initClinicSettings();
});

const apiError = (err) => {
    console.error("MediCare API:", err);
    const msg = err?.message || "Something went wrong. Please try again.";
    if (window.MediCare?.toast) MediCare.toast(msg, "error"); else alert(msg);
};
/* Download managers (e.g. IDM) take the file over, which makes fetch fail even though the download works.
   Stay quiet in that case, but still report it if the server really is unreachable. */
const downloadError = async (err) => {
    if (err instanceof TypeError || err?.name === "AbortError") {
        try { await fetch(`${Api.BASE}/api/specializations`, { cache: "no-store" }); return; } catch (_) { /* server is down */ }
    }
    apiError(err);
};
const pageItems = (result) => Array.isArray(result) ? result : (result?.items || result?.Items || []);
const fmtApiDate = (value) => value ? new Date(value).toLocaleDateString("en-US", { month: "short", day: "numeric", year: "numeric" }) : "—";
const fmtApiTime = (value) => value ? new Date(value).toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" }) : "—";
const isoDate = (date) => `${date.getFullYear()}-${String(date.getMonth()+1).padStart(2,"0")}-${String(date.getDate()).padStart(2,"0")}`;

/* ---------- Patient profile UI ---------- */
// Updates the sidebar card and the "Welcome back" line on every patient page
function applyProfileToPage(profile) {
    const card = document.querySelector(".profile-card");
    if (!card) return;

    const initials = profile.fullName
        .split(/\s+/).filter(Boolean).slice(0, 2)
        .map(word => word[0].toUpperCase()).join("");

    card.querySelector(".avatar").textContent = initials;
    card.querySelector(".profile-name").textContent = profile.fullName;
    const patientId = profile.patientProfileId ? String(profile.patientProfileId).replace(/-/g, "").slice(0, 8).toUpperCase() : "—";
    card.querySelector(".profile-meta").textContent = `Patient ID: ${patientId} • Age ${profile.age || "—"}`;

    const sub = document.querySelector(".page-sub");
    if (sub) sub.textContent = `Welcome back, ${profile.fullName}`;
}

/* ---------- Patient Overview: live dashboard data ---------- */
function initPatientOverview() {
    if (!location.pathname.toLowerCase().endsWith("/overview.html")) return;
    const upcomingHost = document.getElementById("overviewUpcomingAppointments");
    const allergyNotice = document.getElementById("patientAllergyNotice");
    const setText = (id, value) => { const el = document.getElementById(id); if (el) el.textContent = value; };
    const now = new Date();
    const from = new Date(now); from.setFullYear(from.getFullYear() - 1);
    const to = new Date(now); to.setFullYear(to.getFullYear() + 1);
    const dateOnly = d => `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,"0")}-${String(d.getDate()).padStart(2,"0")}`;

    const appointmentsTask = Api.get("/api/appointments/my/search", { From: dateOnly(from), To: dateOnly(to), Page: 1, PageSize: 100 });
    const prescriptionsTask = Api.get("/api/prescriptions/my", { page: 1, pageSize: 100 });
    const allergiesTask = Api.get("/api/patients/me/allergies", { includeInactive: false });

    Promise.allSettled([appointmentsTask, prescriptionsTask, allergiesTask]).then(([appointmentsResult, prescriptionsResult, allergiesResult]) => {
        if (appointmentsResult.status === "fulfilled") {
            const appointments = pageItems(appointmentsResult.value);
            const upcoming = appointments.filter(a => ["Pending", "Confirmed"].includes(String(a.status)) && new Date(a.startUtc) >= now).sort((a,b) => new Date(a.startUtc)-new Date(b.startUtc));
            const completed = appointments.filter(a => String(a.status).toLowerCase() === "completed" && new Date(a.startUtc) >= from && new Date(a.startUtc) <= now);
            setText("overviewUpcomingCount", upcoming.length.toLocaleString("en-US"));
            setText("overviewCompletedCount", completed.length.toLocaleString("en-US"));
            setText("overviewNextVisit", upcoming.length ? `Next: ${fmtApiDate(upcoming[0].startUtc)} at ${fmtApiTime(upcoming[0].startUtc)}` : "No upcoming visits");
            if (upcomingHost) upcomingHost.innerHTML = upcoming.length ? upcoming.slice(0,3).map(a => `<div class="appt-row"><div><div><span class="cell-strong">${escapeHtml(a.doctorName || "Doctor")}</span></div><div class="cell-muted">${fmtApiDate(a.startUtc)} at <strong>${fmtApiTime(a.startUtc)}</strong> · ${escapeHtml(a.reason || "Consultation")}</div></div><span class="badge ${String(a.status).toLowerCase()==="confirmed" ? "badge-confirmed" : "badge-pending"}">${escapeHtml(a.status)}</span></div>`).join("") : '<p class="cell-muted">You have no upcoming appointments. Book a consultation when you need one.</p>';
        } else {
            setText("overviewUpcomingCount", "—"); setText("overviewCompletedCount", "—"); setText("overviewNextVisit", "Appointments unavailable");
            if (upcomingHost) upcomingHost.innerHTML = `<p class="cell-muted">${escapeHtml(appointmentsResult.reason?.message || "Unable to load appointments.")}</p>`;
        }

        if (prescriptionsResult.status === "fulfilled") {
            const prescriptions = pageItems(prescriptionsResult.value);
            const active = prescriptions.filter(p => String(p.status).toLowerCase() === "active");
            setText("overviewPrescriptionCount", active.length.toLocaleString("en-US"));
            setText("overviewPrescriptionLinkNote", active.length ? `${active.length} active medication order(s)` : "No active prescriptions");
        } else {
            setText("overviewPrescriptionCount", "—"); setText("overviewPrescriptionLinkNote", "Prescriptions unavailable");
        }

        if (allergiesResult.status === "fulfilled") {
            const allergies = pageItems(allergiesResult.value).filter(a => a.isActive !== false);
            setText("overviewAllergyCount", allergies.length.toLocaleString("en-US"));
            if (allergyNotice) allergyNotice.innerHTML = `<div class="alert-title">Recorded Allergies</div><p>${allergies.length ? allergies.map(a => escapeHtml(a.allergen)).join(", ") : "No active allergies are currently recorded."}</p>`;
        } else {
            setText("overviewAllergyCount", "—");
            if (allergyNotice) allergyNotice.innerHTML = `<div class="alert-title">Allergy Profile</div><p>${escapeHtml(allergiesResult.reason?.message || "Unable to load allergy information.")}</p>`;
        }
    });
}

/* ---------- Book Appointment page ---------- */

/* ---------- Book Appointment page (live API data) ---------- */

function initBooking() {
    const root = document.getElementById("bookingPage");
    if (!root) return;

    const doctorList = document.getElementById("doctorList");
    const dateList = document.getElementById("dateList");
    const slotList = document.getElementById("slotList");
    const searchInput = document.getElementById("doctorSearch");
    const specialtyFilter = document.getElementById("specialtyFilter");
    const selectedLine = document.getElementById("selectedLine");
    const summaryBox = document.getElementById("summaryBox");
    const summaryText = document.getElementById("summaryText");
    const confirmBtn = document.getElementById("confirmBtn");
    const monthLabel = root.querySelector(".booking-head .pill");

    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const dates = Array.from({ length: 14 }, (_, i) => {
        const d = new Date(today);
        d.setDate(today.getDate() + i);
        return d;
    });
    const state = { doctors: [], doctor: null, date: dates[0], time: null, slots: [], loadingSlots: false, requestId: 0 };

    const slotStart = (slot) => slot?.startUtc || slot?.StartUtc || slot?.start || slot?.Start || null;
    const dateLabel = (date) => date.toLocaleDateString("en-US", { month: "long", year: "numeric" });

    function renderDoctors() {
        const q = searchInput.value.trim().toLowerCase();
        const spec = specialtyFilter.value;
        const rows = state.doctors.filter(d =>
            (!q || String(d.fullName || "").toLowerCase().includes(q)) &&
            (spec === "all" || (d.specializations || []).includes(spec))
        );
        doctorList.innerHTML = rows.length ? rows.map(d => `
            <button type="button" class="doctor-item ${state.doctor?.doctorProfileId === d.doctorProfileId ? "selected" : ""}" data-id="${escapeHtml(d.doctorProfileId)}">
                <span><span class="cell-strong">${escapeHtml(d.fullName || "Doctor")}</span><br><span class="cell-muted">${escapeHtml((d.specializations || []).join(", ") || "General")}</span></span>
                <span class="doctor-fee">${Number(d.consultationFee || 0).toFixed(2)}</span>
            </button>`).join("") : '<p class="cell-muted">No doctors available.</p>';
    }

    function renderDates() {
        dateList.innerHTML = dates.map(d => {
            const value = isoDate(d);
            return `<button type="button" class="date-tile ${value === isoDate(state.date) ? "selected" : ""}" data-date="${value}"><span class="date-day">${d.toLocaleDateString("en-US", { weekday: "short" }).toUpperCase()}</span><span class="date-num">${d.getDate()}</span></button>`;
        }).join("");
        if (monthLabel) monthLabel.textContent = dateLabel(state.date);
    }

    function renderSlots() {
        if (state.loadingSlots) {
            slotList.innerHTML = '<p class="cell-muted">Loading available times...</p>';
            return;
        }
        slotList.innerHTML = state.slots.length ? state.slots.map(slot => {
            const start = slotStart(slot);
            if (!start) return "";
            return `<button type="button" class="slot ${state.time === start ? "selected" : ""}" data-time="${escapeHtml(start)}">${fmtApiTime(start)}</button>`;
        }).join("") : '<p class="cell-muted">No available slots for this date. Choose another day.</p>';
    }

    function renderSummary() {
        if (!state.doctor) {
            selectedLine.textContent = "Choose a doctor to continue.";
            summaryText.textContent = "Choose a doctor and an available time slot.";
            confirmBtn.disabled = true;
            return;
        }
        selectedLine.textContent = `Selected: ${state.doctor.fullName} (${(state.doctor.specializations || []).join(", ")}) • ${Number(state.doctor.consultationFee || 0).toFixed(2)}`;
        summaryText.textContent = state.time ? `${fmtApiDate(state.time)} at ${fmtApiTime(state.time)} • ${state.doctor.fullName}` : "Choose an available time slot to continue.";
        confirmBtn.disabled = !state.time || state.loadingSlots;
    }

    async function loadSlots() {
        const requestId = ++state.requestId;
        state.time = null;
        state.slots = [];
        state.loadingSlots = Boolean(state.doctor);
        renderSlots();
        renderSummary();
        if (!state.doctor) return;
        try {
            const result = await Api.get(`/api/doctors/${encodeURIComponent(state.doctor.doctorProfileId)}/available-slots`, { date: isoDate(state.date) });
            if (requestId !== state.requestId) return;
            state.slots = Array.isArray(result) ? result : (result?.items || result?.Items || []);
            state.loadingSlots = false; // must be cleared before rendering, otherwise "Loading..." stays forever
            renderSlots();
        } catch (err) {
            if (requestId !== state.requestId) return;
            slotList.innerHTML = `<p class="cell-muted">${escapeHtml(err.message || "Unable to load available times.")}</p>`;
        } finally {
            if (requestId === state.requestId) {
                state.loadingSlots = false;
                renderSummary();
            }
        }
    }

    doctorList.addEventListener("click", e => {
        const item = e.target.closest(".doctor-item");
        if (!item) return;
        state.doctor = state.doctors.find(d => d.doctorProfileId === item.dataset.id) || null;
        renderDoctors();
        renderSummary();
        loadSlots();
    });
    dateList.addEventListener("click", e => {
        const tile = e.target.closest(".date-tile");
        if (!tile) return;
        state.date = new Date(`${tile.dataset.date}T00:00:00`);
        renderDates();
        loadSlots();
    });
    slotList.addEventListener("click", e => {
        const slot = e.target.closest(".slot");
        if (!slot || state.loadingSlots) return;
        state.time = slot.dataset.time;
        renderSlots();
        renderSummary();
    });
    searchInput.addEventListener("input", renderDoctors);
    specialtyFilter.addEventListener("change", renderDoctors);

    confirmBtn.addEventListener("click", async () => {
        if (!state.doctor || !state.time || state.loadingSlots) return;
        confirmBtn.disabled = true;
        const original = confirmBtn.textContent;
        confirmBtn.textContent = "Booking...";
        try {
            await Api.post("/api/appointments", {
                doctorProfileId: state.doctor.doctorProfileId,
                startUtc: state.time,
                reason: null
            });
            summaryBox.classList.add("is-done");
            state.time = null;
            await loadSlots();
            summaryText.textContent = "Your appointment request has been submitted successfully.";
        } catch (err) {
            apiError(err);
            renderSummary();
        } finally {
            confirmBtn.textContent = original;
        }
    });

    async function loadDirectory() {
        doctorList.innerHTML = '<p class="cell-muted">Loading doctors...</p>';
        try {
            const [directory, specialties] = await Promise.all([
                Api.get("/api/doctors", { pageNumber: 1, pageSize: 100 }),
                Api.get("/api/specializations", null, { auth: false })
            ]);
            state.doctors = directory?.items || directory?.Items || [];
            const names = (specialties || []).map(x => x.name || x.Name).filter(Boolean);
            specialtyFilter.innerHTML = '<option value="all">All Specialties</option>' + names.map(name => `<option value="${escapeHtml(name)}">${escapeHtml(name)}</option>`).join("");
            state.doctor = state.doctors[0] || null;
            renderDoctors();
            renderDates();
            renderSummary();
            await loadSlots();
        } catch (err) {
            apiError(err);
            doctorList.innerHTML = `<p class="cell-muted">${escapeHtml(err.message || "Unable to load doctors.")}</p>`;
        }
    }

    renderDates();
    loadDirectory();
}

/* ---------- My Appointments page ---------- */

function initMyAppointments() {
    const table = document.getElementById("appointmentsTable");
    if (!table) return;
    const body = table.querySelector("tbody");
    async function load() {
        try {
            const result = await Api.get("/api/appointments/my/search", { page: 1, pageSize: 100 });
            const rows = pageItems(result);
            body.innerHTML = rows.length ? rows.map(a => {
                const status = String(a.status || "Pending");
                const normalizedStatus = status.toLowerCase();
                const cls = normalizedStatus === "confirmed" ? "badge-confirmed" : normalizedStatus === "completed" ? "badge-completed" : ["cancelled", "rejected", "rescheduled", "noshow"].includes(normalizedStatus) ? "badge-cancelled" : "badge-pending";
                const canManage = ["Pending", "Confirmed"].includes(status);
                return `<tr data-id="${escapeHtml(a.id)}" data-doctor="${escapeHtml(a.doctorProfileId)}" data-start="${escapeHtml(a.startUtc || "")}"><td><div class="cell-strong">${escapeHtml(a.doctorName || "Doctor")}</div><div class="cell-sub">${escapeHtml(a.reason || "Consultation")}</div></td><td><div class="cell-strong">${fmtApiDate(a.startUtc)}</div><div class="cell-muted">${fmtApiTime(a.startUtc)}</div></td><td>${Number(a.feeSnapshot || 0).toFixed(2)}</td><td><span class="badge ${cls} js-status">${escapeHtml(status)}</span></td><td class="col-actions">${canManage ? '<button class="btn js-reschedule" type="button">Reschedule</button> <button class="btn btn-danger-outline js-cancel" type="button">Cancel</button>' : '<span class="cell-muted">—</span>'}</td></tr>`;
            }).join("") : '<tr><td colspan="5" class="cell-muted">No appointments found.</td></tr>';
        } catch (err) { apiError(err); }
    }
    table.addEventListener("click", async e => {
        const rescheduleBtn = e.target.closest(".js-reschedule");
        if (rescheduleBtn) {
            const row = rescheduleBtn.closest("tr");
            const minDate = isoDate(new Date());
            const date = prompt(`Enter the new appointment date (YYYY-MM-DD). Earliest date: ${minDate}`);
            if (!date) return;
            const dateParts = date.match(/^(\d{4})-(\d{2})-(\d{2})$/);
            const parsedDate = dateParts ? new Date(Number(dateParts[1]), Number(dateParts[2]) - 1, Number(dateParts[3])) : null;
            const isRealDate = parsedDate && parsedDate.getFullYear() === Number(dateParts[1]) &&
                parsedDate.getMonth() === Number(dateParts[2]) - 1 && parsedDate.getDate() === Number(dateParts[3]);
            if (!isRealDate || date < minDate) {
                alert("Please enter a real future date in YYYY-MM-DD format.");
                return;
            }
            rescheduleBtn.disabled = true;
            try {
                const result = await Api.get(`/api/doctors/${encodeURIComponent(row.dataset.doctor)}/available-slots`, { date });
                const slots = pageItems(result);
                const getStart = slot => slot?.startUtc || slot?.StartUtc || slot?.start || slot?.Start;
                const currentStart = row.dataset.start ? Date.parse(row.dataset.start) : NaN;
                const available = slots
                    .filter(slot => getStart(slot) && Number.isFinite(Date.parse(getStart(slot))))
                    .filter(slot => !Number.isFinite(currentStart) || Date.parse(getStart(slot)) !== currentStart)
                    .sort((a, b) => Date.parse(getStart(a)) - Date.parse(getStart(b)));
                if (!available.length) {
                    alert("No available slots were found for this date. Please choose another date.");
                    return;
                }
                const options = available.map((slot, i) => `${i + 1}. ${fmtApiTime(getStart(slot))}`).join("\n");
                const choice = prompt(`Available times for ${date}:\n${options}\n\nEnter the number of your preferred time:`);
                if (choice === null) return;
                const index = /^\d+$/.test(String(choice).trim()) ? Number(choice) - 1 : NaN;
                if (!Number.isInteger(index) || index < 0 || index >= available.length) {
                    alert("Invalid time selection.");
                    return;
                }
                const selectedStartUtc = new Date(getStart(available[index])).toISOString();
                await Api.post(`/api/appointments/${row.dataset.id}/reschedule`, { startUtc: selectedStartUtc });
                if (window.MediCare?.toast) MediCare.toast("Appointment rescheduled successfully.");
                await load();
            } catch (err) { apiError(err); }
            finally { rescheduleBtn.disabled = false; }
            return;
        }
        const btn = e.target.closest(".js-cancel"); if (!btn) return;
        const row = btn.closest("tr");
        const reasonInput = prompt("Optional cancellation reason (maximum 300 characters):", "");
        if (reasonInput === null) return;
        const cancellationReason = reasonInput.trim();
        if (cancellationReason.length > 300) {
            apiError(new Error("The cancellation reason cannot exceed 300 characters."));
            return;
        }
        if (!confirm("Cancel this appointment? This action cannot be undone.")) return;
        btn.disabled = true;
        try {
            await Api.post(`/api/appointments/${row.dataset.id}/cancel`, { reason: cancellationReason || null });
            if (window.MediCare?.toast) MediCare.toast("Appointment cancelled successfully.");
            await load();
        } catch (err) { btn.disabled = false; apiError(err); }
    });
    load();
}

/* ---------- Medical History page ---------- */

function initMedicalHistory() {
    const form = document.getElementById("historyForm");
    if (!form) return;
    const fields = ["conditions", "medications", "surgeries", "notes", "other"];
    const fieldLabels = fields.map(key => key[0].toUpperCase() + key.slice(1));
    const parseHistorySummary = (summary) => {
        const source = String(summary || "").trim();
        const values = Object.fromEntries(fields.map(key => [key, ""]));
        if (!source) return values;

        // Read the structured format written by this page without nesting the
        // previous summary inside the Conditions field on every subsequent save.
        const labelPattern = fieldLabels.join("|");
        const sectionPattern = new RegExp(`(?:^|\\n\\n)(${labelPattern}):\\s*([\\s\\S]*?)(?=\\n\\n(?:${labelPattern}):|$)`, "gi");
        let match;
        let found = false;
        while ((match = sectionPattern.exec(source)) !== null) {
            const key = match[1].toLowerCase();
            if (Object.prototype.hasOwnProperty.call(values, key)) {
                values[key] = match[2].trim();
                found = true;
            }
        }
        // Preserve older free-text history that predates the structured format.
        if (!found) values.conditions = source;
        return values;
    };
    Api.get("/api/patients/me").then(profile => {
        const parsed = parseHistorySummary(profile.medicalHistorySummary);
        fields.forEach(key => { form.elements[key].value = parsed[key]; });
    }).catch(apiError);
    form.addEventListener("submit", async e => {
        e.preventDefault();
        const btn = form.querySelector("button[type='submit']");
        const original = btn.textContent;
        const summary = fields.map(key => {
            const value = form.elements[key].value.trim();
            return value ? `${key[0].toUpperCase()}${key.slice(1)}: ${value}` : "";
        }).filter(Boolean).join("\n\n");
        btn.disabled = true; btn.textContent = "Saving...";
        try {
            const profile = await Api.get("/api/patients/me");
            await Api.put("/api/patients/me", {
                fullName: profile.fullName,
                phoneNumber: profile.phoneNumber || "",
                dateOfBirth: profile.dateOfBirth || null,
                gender: profile.gender || null,
                address: profile.address || null,
                emergencyContact: profile.emergencyContact || null,
                medicalHistorySummary: summary
            });
            btn.textContent = "Saved to EHR";
            setTimeout(() => { btn.textContent = original; btn.disabled = false; }, 1600);
        } catch (err) { btn.textContent = original; btn.disabled = false; apiError(err); }
    });
}

/* ---------- Allergies page ---------- */

const ALLERGY_CATEGORIES = [
    { title: "Medications", items: ["Penicillin", "Amoxicillin", "Aspirin", "Ibuprofen", "Sulfa Drugs", "Codeine"] },
    { title: "Foods", items: ["Peanuts", "Tree Nuts", "Shellfish", "Dairy / Lactose", "Eggs", "Soy"] },
    { title: "Environmental & Pollen", items: ["Pollen", "Ragweed", "Mold Spores", "Pet Dander"] },
    { title: "Dust, Latex & Stings", items: ["Dust Mites", "Latex", "Bee / Wasp Stings", "Nickel"] }
];

function escapeHtml(text) {
    return String(text).replace(/[&<>"']/g, c => (
        { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]
    ));
}

function initAllergies() {
    const root = document.getElementById("allergyPage");
    if (!root) return;
    const selected = new Map();
    const activeList = document.getElementById("activeAllergies");
    const activeCount = document.getElementById("activeCount");
    const categories = document.getElementById("allergyCategories");
    const searchInput = document.getElementById("allergySearch");
    const customInput = document.getElementById("customAllergy");
    const addBtn = document.getElementById("addCustomBtn");
    const syncBtn = document.getElementById("syncBtn");

    function renderActive() {
        activeCount.textContent = selected.size;
        activeList.innerHTML = selected.size ? [...selected.values()].map(a => `
          <span class="chip chip-active">${escapeHtml(a.allergen)}
            <button type="button" class="chip-edit" data-id="${escapeHtml(a.id)}" aria-label="Edit ${escapeHtml(a.allergen)}" title="Edit">✎</button>
            <button type="button" class="chip-remove" data-id="${escapeHtml(a.id)}" aria-label="Remove ${escapeHtml(a.allergen)}">&times;</button>
          </span>`).join("") : `<span class="cell-muted">No allergies recorded.</span>`;
    }
    function renderCategories() {
        const q = searchInput.value.trim().toLowerCase();
        const html = ALLERGY_CATEGORIES.map(cat => {
            const items = cat.items.filter(i => i.toLowerCase().includes(q));
            if (!items.length) return "";
            return `<div class="allergy-box"><div class="allergy-box-title">${escapeHtml(cat.title)}</div><div class="chip-list">${items.map(name => {
                const on = [...selected.values()].some(a => a.allergen.toLowerCase() === name.toLowerCase());
                return `<button type="button" class="chip allergen ${on ? "selected" : ""}" data-name="${escapeHtml(name)}">${on ? "✓" : "+"} ${escapeHtml(name)}</button>`;
            }).join("")}</div></div>`;
        }).join("");
        categories.innerHTML = html || `<p class="cell-muted">No allergens match your search.</p>`;
    }
    const renderAll = () => { renderActive(); renderCategories(); };
    async function load() {
        try {
            const rows = await Api.get("/api/patients/me/allergies");
            selected.clear();
            (rows || []).filter(a => a.isActive).forEach(a => selected.set(a.id, a));
            renderAll();
        } catch (err) { apiError(err); }
    }
    root.addEventListener("click", async e => {
        const edit = e.target.closest(".chip-edit");
        if (edit) {
            const current = selected.get(edit.dataset.id); if (!current) return;
            const reaction = prompt(`Reaction for ${current.allergen} (leave blank if unknown):`, current.reaction || "");
            if (reaction === null) return;
            const notes = prompt("Additional allergy notes:", current.notes || "");
            if (notes === null) return;
            edit.disabled = true;
            try {
                const updated = await Api.put(`/api/patients/me/allergies/${edit.dataset.id}`, { allergen: current.allergen, reaction: reaction.trim() || null, notes: notes.trim() || null, isActive: true });
                selected.set(updated.id, updated); renderAll();
            } catch (err) { edit.disabled = false; apiError(err); }
            return;
        }
        const remove = e.target.closest(".chip-remove");
        if (remove) {
            try { await Api.del(`/api/patients/me/allergies/${remove.dataset.id}`); selected.delete(remove.dataset.id); renderAll(); }
            catch (err) { apiError(err); }
            return;
        }
        const chip = e.target.closest(".allergen");
        if (chip) await addAllergy(chip.dataset.name);
    });
    async function addAllergy(name) {
        if ([...selected.values()].some(a => a.allergen.toLowerCase() === name.toLowerCase())) return;
        try {
            const item = await Api.post("/api/patients/me/allergies", { allergen: name, reaction: null, notes: null });
            selected.set(item.id, item); renderAll();
        } catch (err) { apiError(err); }
    }
    searchInput.addEventListener("input", renderCategories);
    async function addCustom() {
        const value = customInput.value.trim();
        if (!value) return;
        const known = [...ALLERGY_CATEGORIES.flatMap(c => c.items)].find(n => n.toLowerCase() === value.toLowerCase()) || value;
        await addAllergy(known); customInput.value = "";
    }
    addBtn.addEventListener("click", addCustom);
    customInput.addEventListener("keydown", e => { if (e.key === "Enter") { e.preventDefault(); addCustom(); } });
    syncBtn.addEventListener("click", async () => {
        const original = syncBtn.textContent; syncBtn.disabled = true; syncBtn.textContent = "Refreshing...";
        await load(); syncBtn.textContent = "Allergy Profile Synced";
        setTimeout(() => { syncBtn.textContent = original; syncBtn.disabled = false; }, 1600);
    });
    load();
}

/* ---------- Profile Settings page ---------- */

function initProfileSettings() {
    const form = document.getElementById("profileForm");
    if (!form) return;
    const btn = form.querySelector("button[type='submit']");
    let profile = null;

    const fill = (data) => {
        profile = data;
        form.elements.fullName.value = data.fullName || "";
        form.elements.phone.value = data.phoneNumber || "";
        form.elements.email.value = data.email || "";
        form.elements.address.value = data.address || "";
        if (data.dateOfBirth) {
            const dob = new Date(data.dateOfBirth);
            let age = new Date().getFullYear() - dob.getFullYear();
            const beforeBirthday = new Date() < new Date(new Date().getFullYear(), dob.getMonth(), dob.getDate());
            form.elements.age.value = String(Math.max(0, age - (beforeBirthday ? 1 : 0)));
        } else form.elements.age.value = "";
        applyProfileToPage({ fullName: data.fullName || "Patient", age: form.elements.age.value || "—", patientProfileId: data.patientProfileId });
    };

    Api.get("/api/patients/me").then(fill).catch(apiError);
    form.elements.email.readOnly = true;
    form.elements.age.readOnly = true;
    form.elements.age.title = "Age is calculated from your date of birth on file.";

    form.addEventListener("submit", async (e) => {
        e.preventDefault();
        const fullName = form.elements.fullName.value.trim();
        const phoneNumber = form.elements.phone.value.trim();
        if (!fullName || !phoneNumber) { alert("Please enter your name and phone number."); return; }
        const body = {
            fullName,
            phoneNumber,
            dateOfBirth: profile?.dateOfBirth || null,
            gender: profile?.gender || null,
            address: form.elements.address.value.trim() || null,
            emergencyContact: profile?.emergencyContact || null,
            medicalHistorySummary: profile?.medicalHistorySummary || null
        };
        btn.disabled = true;
        try {
            const updated = await Api.put("/api/patients/me", body);
            fill(updated);
            const original = btn.textContent;
            btn.textContent = "Profile Updated";
            setTimeout(() => { btn.textContent = original; btn.disabled = false; }, 1800);
        } catch (err) { btn.disabled = false; apiError(err); }
    });
}

/* ---------- Patient: Medical records and prescriptions ---------- */
function initPatientReadOnlyLists() {
    const recordsPage = location.pathname.toLowerCase().endsWith("medical-records.html");
    const prescriptionsPage = location.pathname.toLowerCase().endsWith("prescriptions.html");
    if (recordsPage) {
        const main = document.querySelector("main.main");
        const cards = main?.querySelectorAll("article.card");
        if (!main || !cards?.length) return;
        Api.get("/api/medical-records/my", { page: 1, pageSize: 100 }).then(result => {
            const rows = pageItems(result);
            const template = cards[0];
            main.querySelectorAll("article.card").forEach(x => x.remove());
            if (!rows.length) main.insertAdjacentHTML("beforeend", '<article class="card"><div class="card-body"><p class="cell-muted">No medical records are available yet.</p></div></article>');
            rows.forEach(r => {
                const card = template.cloneNode(true);
                card.querySelector(".badge-specialty")?.replaceChildren(document.createTextNode("Medical Record"));
                const title = card.querySelector(".record-title"); if (title) title.textContent = r.diagnosis || "Medical visit";
                const doctor = card.querySelector(".record-doctor strong"); if (doctor) doctor.textContent = r.doctorName || "—";
                const date = card.querySelector(".record-top .pill"); if (date) date.textContent = fmtApiDate(r.createdAtUtc);
                const boxes = card.querySelectorAll(".record-box .cell-muted");
                if (boxes[0]) boxes[0].textContent = "Open the medical record to review visit symptoms.";
                if (boxes[1]) boxes[1].textContent = r.diagnosis || "—";
                card.querySelector(".attachments")?.remove();
                const actions = document.createElement("div");
                actions.className = "record-actions";
                actions.style.cssText = "display:flex;justify-content:flex-end;margin-top:14px";
                actions.innerHTML = `<button type="button" class="btn btn-primary js-view-medical-record" data-record-id="${escapeHtml(r.id)}">View Full Record</button>`;
                card.querySelector(".card-body")?.appendChild(actions);
                main.appendChild(card);
            });
            main.addEventListener("click", async event => {
                const button = event.target.closest(".js-view-medical-record");
                if (!button) return;
                const recordId = button.dataset.recordId;
                button.disabled = true;
                button.textContent = "Loading…";
                try {
                    const record = await Api.get(`/api/medical-records/${encodeURIComponent(recordId)}`);
                    showPatientMedicalRecord(record);
                } catch (error) { apiError(error); }
                finally { button.disabled = false; button.textContent = "View Full Record"; }
            });
            loadPatientDocuments(main);
        }).catch(apiError);
    }
    function showPatientMedicalRecord(record) {
        let dialog = document.getElementById("patientMedicalRecordDialog");
        if (!dialog) {
            dialog = document.createElement("dialog");
            dialog.id = "patientMedicalRecordDialog";
            dialog.style.cssText = "width:min(760px,calc(100% - 28px));max-height:85vh;overflow:auto;border:0;border-radius:16px;padding:0;box-shadow:0 20px 60px #0003";
            document.body.appendChild(dialog);
            dialog.addEventListener("click", event => { if (event.target === dialog || event.target.closest("[data-close-record]") ) dialog.close(); });
        }
        const docs = record.documents || [];
        const revisions = record.revisions || [];
        const prescriptions = record.prescriptions || [];
        dialog.innerHTML = `<div style="padding:22px;border-bottom:1px solid #e5e7eb;display:flex;justify-content:space-between;gap:16px;align-items:start"><div><h2 style="margin:0 0 6px">Medical Record</h2><p class="cell-muted" style="margin:0">${escapeHtml(record.doctorName || "Treating physician")} · ${fmtApiDate(record.createdAtUtc)}</p></div><button type="button" class="btn" data-close-record aria-label="Close">Close</button></div><div style="padding:22px;display:grid;gap:18px"><section><h3>Recorded Symptoms</h3><p class="cell-muted">${escapeHtml(record.symptoms || "—")}</p></section><section><h3>Diagnosis</h3><p class="cell-muted">${escapeHtml(record.diagnosis || "—")}</p></section><section><h3>Treatment Notes</h3><p class="cell-muted" style="white-space:pre-wrap">${escapeHtml(record.treatmentNotes || "—")}</p></section><section><h3>Prescriptions</h3>${prescriptions.length ? prescriptions.map(rx => `<div style="padding:10px 0;border-bottom:1px solid #e5e7eb"><strong>${escapeHtml(rx.status || "Prescription")} · ${fmtApiDate(rx.createdAtUtc)}</strong><div class="cell-muted">${(rx.items || []).map(item => `${escapeHtml(item.medicationName)} — ${escapeHtml(item.dosage)} — ${escapeHtml(item.frequency)} — ${item.durationDays} days`).join("<br>")}</div>${rx.instructions ? `<p class="cell-muted">${escapeHtml(rx.instructions)}</p>` : ""}</div>`).join("") : '<p class="cell-muted">No prescriptions attached to this record.</p>'}</section><section><h3>Attached Documents</h3>${docs.length ? docs.map(doc => `<div style="display:flex;justify-content:space-between;align-items:center;gap:12px;padding:9px 0;border-bottom:1px solid #e5e7eb"><span>${escapeHtml(doc.originalFileName || "Medical document")}</span><button type="button" class="btn js-record-download" data-document-id="${escapeHtml(doc.id)}" data-file-name="${escapeHtml(doc.originalFileName || "medical-document")}">Download</button></div>`).join("") : '<p class="cell-muted">No documents attached to this record.</p>'}</section><section><h3>Revision History</h3>${revisions.length ? revisions.map(revision => `<div style="padding:10px 0;border-bottom:1px solid #e5e7eb"><strong>Revision ${revision.revisionNumber} · ${fmtApiDate(revision.editedAtUtc)}</strong><div class="cell-muted">Edited by ${escapeHtml(revision.editedByName || "Care team")}</div><p class="cell-muted"><strong>Symptoms:</strong> ${escapeHtml(revision.symptoms || "—")}</p><p class="cell-muted"><strong>Diagnosis:</strong> ${escapeHtml(revision.diagnosis || "—")}</p><p class="cell-muted"><strong>Treatment:</strong> ${escapeHtml(revision.treatmentNotes || "—")}</p></div>`).join("") : '<p class="cell-muted">No previous revisions.</p>'}</section></div>`;
        dialog.querySelectorAll(".js-record-download").forEach(button => button.addEventListener("click", async () => {
            button.disabled = true;
            try {
                const response = await fetch(`${Api.BASE}/api/medical-documents/${encodeURIComponent(button.dataset.documentId)}/download`, { headers: { Authorization: `Bearer ${Auth.token()}` } });
                if (!response.ok) throw new Error(`Download failed (${response.status}).`);
                const blob = await response.blob();
                const url = URL.createObjectURL(blob);
                const link = document.createElement("a"); link.href = url; link.download = button.dataset.fileName; document.body.appendChild(link); link.click(); link.remove(); URL.revokeObjectURL(url);
            } catch (error) { downloadError(error); }
            finally { button.disabled = false; }
        }));
        if (!dialog.open) dialog.showModal();
    }

    async function loadPatientDocuments(main) {
        try {
            const profile = await Api.get("/api/patients/me");
            const patientId = profile.patientProfileId || profile.id;
            if (!patientId) return;
            const docs = pageItems(await Api.get(`/api/medical-documents/patients/${encodeURIComponent(patientId)}`));
            const section = document.createElement("section");
            section.className = "card";
            section.innerHTML = `<div class="card-header"><div><h2 class="card-title">Medical Attachments</h2><p class="card-sub">Upload or manage your lab reports, imaging files, and other medical documents. PDF, JPG, and PNG files up to 10 MB are supported.</p></div></div><div class="card-body"><form id="patientMedicalDocumentUpload" class="form-grid" style="display:flex;align-items:end;gap:12px;flex-wrap:wrap;margin-bottom:18px"><div class="field" style="flex:1;min-width:220px"><label for="patientMedicalDocumentFile">Choose medical document</label><input class="input" id="patientMedicalDocumentFile" name="file" type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" required /></div><button class="btn btn-primary" type="submit">Upload Document</button></form><div id="patientMedicalDocumentMessage" class="cell-muted" role="status" aria-live="polite"></div><div id="patientDocumentRows"></div></div>`;
            const list = section.querySelector("#patientDocumentRows");
            const message = section.querySelector("#patientMedicalDocumentMessage");
            const renderDocuments = rows => {
                list.innerHTML = rows.length ? rows.map(d => `<div class="document-row" data-document-row="${escapeHtml(d.id)}" style="display:flex;align-items:center;justify-content:space-between;gap:12px;padding:12px 0;border-bottom:1px solid #e5e7eb"><div><strong>${escapeHtml(d.originalFileName || "Medical document")}</strong><div class="cell-muted">${escapeHtml(d.uploadedByName || "Care team")} • ${fmtApiDate(d.uploadedAtUtc)} • ${(Number(d.sizeBytes || 0) / 1024).toFixed(1)} KB</div></div><div style="display:flex;gap:8px;flex-wrap:wrap"><button type="button" class="btn js-download-medical-document" data-id="${escapeHtml(d.id)}" data-name="${escapeHtml(d.originalFileName || "medical-document")}">Download</button><button type="button" class="btn btn--reject js-delete-medical-document" data-id="${escapeHtml(d.id)}">Delete</button></div></div>`).join("") : '<p class="cell-muted">No medical attachments have been uploaded or shared with you.</p>';
            };
            renderDocuments(docs);
            const uploadForm = section.querySelector("#patientMedicalDocumentUpload");
            uploadForm.addEventListener("submit", async e => {
                e.preventDefault();
                const fileInput = uploadForm.elements.file;
                const file = fileInput.files?.[0];
                if (!file) return;
                const allowed = new Set(["application/pdf", "image/jpeg", "image/png"]);
                if (!allowed.has(file.type)) { message.textContent = "Only PDF, JPG, and PNG files are supported."; return; }
                if (file.size > 10 * 1024 * 1024) { message.textContent = "The selected file exceeds the 10 MB limit."; return; }
                const submit = uploadForm.querySelector("button[type='submit']");
                submit.disabled = true; message.textContent = "Uploading document…";
                try {
                    const formData = new FormData();
                    formData.append("PatientProfileId", patientId);
                    formData.append("File", file, file.name);
                    await Api.postForm("/api/medical-documents", formData);
                    const refreshed = await Api.get(`/api/medical-documents/patients/${encodeURIComponent(patientId)}`);
                    renderDocuments(pageItems(refreshed));
                    uploadForm.reset(); message.textContent = "Document uploaded successfully.";
                } catch (err) { message.textContent = err.message || "Upload failed."; }
                finally { submit.disabled = false; }
            });
            list.addEventListener("click", async e => {
                const deleteButton = e.target.closest(".js-delete-medical-document");
                if (deleteButton) {
                    if (!window.confirm("Delete this medical attachment? This action cannot be undone.")) return;
                    deleteButton.disabled = true;
                    try {
                        await Api.del(`/api/medical-documents/${encodeURIComponent(deleteButton.dataset.id)}`);
                        const row = list.querySelector(`[data-document-row="${CSS.escape(deleteButton.dataset.id)}"]`);
                        row?.remove();
                        if (!list.querySelector("[data-document-row]")) list.innerHTML = '<p class="cell-muted">No medical attachments have been uploaded or shared with you.</p>';
                        MediCare.toast("Medical attachment deleted.");
                    } catch (err) { deleteButton.disabled = false; apiError(err); }
                    return;
                }
                const button = e.target.closest(".js-download-medical-document");
                if (!button) return;
                button.disabled = true;
                try {
                    const response = await fetch(`${Api.BASE}/api/medical-documents/${encodeURIComponent(button.dataset.id)}/download`, { headers: { Authorization: `Bearer ${Auth.token()}` } });
                    if (!response.ok) throw new Error(`Download failed (${response.status}).`);
                    const blob = await response.blob();
                    const url = URL.createObjectURL(blob);
                    const link = document.createElement("a"); link.href = url; link.download = button.dataset.name; document.body.appendChild(link); link.click(); link.remove(); URL.revokeObjectURL(url);
                } catch (err) { downloadError(err); }
                finally { button.disabled = false; }
            });
            main.appendChild(section);
        } catch (err) { apiError(err); }
    }

    if (prescriptionsPage) {
        const grid = document.querySelector(".rx-grid");
        if (!grid) return;
        Api.get("/api/prescriptions/my", { page: 1, pageSize: 100 }).then(result => {
            const rows = pageItems(result);
            grid.innerHTML = rows.length ? rows.map(r => `<article class="card rx-card"><div class="card-body"><div class="rx-top"><div><div class="rx-meta">Prescription • ${escapeHtml(r.status || "Active")}</div><h3 class="rx-doctor">${escapeHtml(r.doctorName || "Treating physician")}</h3></div><span class="rx-date">${fmtApiDate(r.createdAtUtc)}</span></div><div class="rx-items">${(r.items || []).map(item => `<div class="rx-item"><div class="rx-item-top"><span class="cell-strong">℞ ${escapeHtml(item.medicationName)} (${escapeHtml(item.dosage)})</span><span class="rx-duration">${item.durationDays} Days</span></div><p class="cell-muted">${escapeHtml(item.frequency)}${item.instructions ? ` — ${escapeHtml(item.instructions)}` : ""}</p></div>`).join("")}</div>${r.instructions ? `<p class="cell-muted">${escapeHtml(r.instructions)}</p>` : ""}</div></article>`).join("") : '<p class="cell-muted">No prescriptions found.</p>';
        }).catch(apiError);
    }
}

/* ---------- Admin: Export buttons (shared by all admin pages) ---------- */

function initExportButtons() {
    document.querySelectorAll("[data-export]").forEach(btn => {
        btn.addEventListener("click", () => {
            if (btn.dataset.export === "pdf") {
                window.print();
            } else {
                exportTableToCsv();
            }
        });
    });
}

// Exports the first table on the page as a CSV file (opens in Excel)
function exportTableToCsv() {
    const table = document.querySelector("table.table");
    if (!table) {
        alert("There is no table to export on this page.");
        return;
    }

    const rows = [...table.querySelectorAll("tr")].map(tr =>
        [...tr.children]
            .map(cell => `"${cell.innerText.replace(/\s+/g, " ").trim().replace(/"/g, '""')}"`)
            .join(",")
    );

    const blob = new Blob(["\ufeff" + rows.join("\r\n")], { type: "text/csv;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "medicare-export.csv";
    link.click();
    URL.revokeObjectURL(url);
}

/* ---------- Admin: Analytics page (Chart.js) ---------- */

function initAnalytics() {
    const monthlyCanvas = document.getElementById("monthlyChart");
    if (!monthlyCanvas) return;
    if (typeof Chart === "undefined") { console.warn("Chart.js did not load."); return; }
    const stats = [...document.querySelectorAll(".stats .stat")];
    const monthNames = ["Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov","Dec"];
    const year = new Date().getFullYear();
    Promise.all([
        Api.get("/api/admin/reports/overview"),
        Api.get("/api/admin/reports/appointments/monthly", { year }),
        Api.get("/api/admin/reports/revenue/monthly", { year }),
        Api.get("/api/admin/reports/specializations/top", { take: 8 }),
        Api.get("/api/admin/reports/doctors/top", { take: 8 }),
        Api.get("/api/admin/reports/patients/trends")
    ]).then(([overview, appointments, revenue, specialties, doctors, patientTrends]) => {
        const counts = overview.appointmentsByStatus || [];
        const completed = counts.find(x => x.status === "Completed")?.count || 0;
        const completionRate = overview.totalAppointments ? (completed / overview.totalAppointments * 100) : 0;
        const setStat = (i, value, note) => {
            if (!stats[i]) return;
            const valueEl = stats[i].querySelector(".stat-value"), noteEl = stats[i].querySelector(".stat-note");
            if (valueEl) valueEl.textContent = value;
            if (noteEl) noteEl.textContent = note;
        };
        setStat(0, Number(overview.totalAppointments || 0).toLocaleString("en-US"), "All recorded appointments");
        setStat(1, Number(overview.expectedRevenue || 0).toLocaleString("en-US", { maximumFractionDigits: 2 }), "Expected revenue from completed visits");
        setStat(2, `${completionRate.toFixed(1)}%`, `${completed} completed appointments`);
        setStat(3, `${overview.approvedDoctors || 0} Doctors`, `${overview.pendingDoctors || 0} pending credential review`);

        const apptMonths = appointments.months || [], revenueMonths = revenue.months || [];
        const reportMonths = Array.from({ length: 12 }, (_, index) => index + 1);
        const appointmentByMonth = new Map(apptMonths.map(item => [Number(item.month), item]));
        const revenueByMonth = new Map(revenueMonths.map(item => [Number(item.month), item]));
        new Chart(monthlyCanvas, {
            type: "bar",
            data: { labels: reportMonths.map(month => monthNames[month - 1]), datasets: [
                { label: "Appointments", data: reportMonths.map(month => appointmentByMonth.get(month)?.total || 0), backgroundColor: "#4a90d9", borderRadius: 4, yAxisID: "y" },
                { label: "Expected Revenue", data: reportMonths.map(month => revenueByMonth.get(month)?.expectedRevenue || 0), type: "line", borderColor: "#20a7bd", backgroundColor: "#20a7bd", tension: .25, yAxisID: "y1" }
            ]},
            options: { responsive: true, maintainAspectRatio: false, interaction: { mode: "index", intersect: false }, scales: {
                y: { beginAtZero: true, title: { display: true, text: "Appointments" } },
                y1: { beginAtZero: true, position: "right", grid: { drawOnChartArea: false }, title: { display: true, text: "Revenue" } }
            }}
        });
        const specialtyRows = specialties || [];
        new Chart(document.getElementById("specialtyChart"), {
            type: "doughnut", data: { labels: specialtyRows.map(x => x.name), datasets: [{ data: specialtyRows.map(x => x.completedAppointments), backgroundColor: ["#4a90d9", "#20a7bd", "#1d3048", "#6b9fcf", "#8bc9d5", "#a9b7c6", "#7b8da6", "#c4d7e7"], borderWidth: 0 }] },
            options: { responsive: true, maintainAspectRatio: false, cutout: "58%", plugins: { legend: { position: "bottom" } } }
        });
        new Chart(document.getElementById("statusChart"), {
            type: "bar", data: { labels: counts.map(x => x.status), datasets: [{ data: counts.map(x => x.count), backgroundColor: "#4a90d9", borderRadius: 4, barThickness: 22 }] },
            options: { indexAxis: "y", responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { x: { beginAtZero: true }, y: { grid: { display: false } } } }
        });
        const ageBands = patientTrends.ageBands || [];
        const ageCanvas = document.getElementById("patientAgeChart");
        if (ageCanvas) new Chart(ageCanvas, {
            type: "doughnut",
            data: { labels: ageBands.map(x => x.band), datasets: [{ data: ageBands.map(x => x.count), backgroundColor: ["#4a90d9", "#20a7bd", "#1d3048", "#6b9fcf", "#8bc9d5"], borderWidth: 0 }] },
            options: { responsive: true, maintainAspectRatio: false, cutout: "58%", plugins: { legend: { position: "bottom" } } }
        });
        const missingBirthDate = document.getElementById("patientsWithoutBirthDate");
        if (missingBirthDate) missingBirthDate.textContent = `${Number(patientTrends.patientsWithoutBirthDate || 0).toLocaleString("en-US")} patient(s) have no date of birth on file.`;
        const registrations = patientTrends.registrations || [];
        const registrationCanvas = document.getElementById("patientRegistrationChart");
        if (registrationCanvas) new Chart(registrationCanvas, {
            type: "line",
            data: { labels: registrations.map(x => new Date(x.year, x.month - 1, 1).toLocaleDateString("en-US", { month: "short", year: "numeric" })), datasets: [{ label: "New patients", data: registrations.map(x => x.count), borderColor: "#20a7bd", backgroundColor: "rgba(32,167,189,.12)", fill: true, tension: .25 }] },
            options: { responsive: true, maintainAspectRatio: false, scales: { y: { beginAtZero: true, ticks: { precision: 0 } } }, plugins: { legend: { display: false } } }
        });
        const doctorBody = document.querySelector(".charts-bottom .table tbody");
        if (doctorBody) doctorBody.innerHTML = (doctors || []).map(d => `<tr><td class="cell-strong">${escapeHtml(d.doctorName)}</td><td class="cell-sub">${escapeHtml(d.city || "—")}</td><td class="cell-strong">${d.completedAppointments || 0}</td><td class="num-right cell-money">${Number(d.expectedRevenue || 0).toLocaleString("en-US", { maximumFractionDigits: 2 })}</td></tr>`).join("") || '<tr><td colspan="4" class="cell-muted">No report data available.</td></tr>';
    }).catch(apiError);
}

/* ---------- Admin: Doctor Management page ---------- */

function initDoctorManagement() {
    const pendingList = document.getElementById("pendingList");
    if (!pendingList) return;
    const activeBody = document.getElementById("activeDoctors"), navBadge = document.getElementById("pendingBadge");
    let doctors = [];
    let inspectedDoctorId = null;

    async function load() {
        try {
            const result = await Api.get("/api/admin/doctors", { page: 1, pageSize: 100 });
            doctors = pageItems(result);
            render();
        } catch (err) { apiError(err); }
    }

    function render() {
        const pending = doctors.filter(d => String(d.approvalStatus).toLowerCase() === "pendingapproval");
        const active = doctors.filter(d => String(d.approvalStatus).toLowerCase() === "approved");
        pendingList.innerHTML = pending.length ? pending.map(d => `
            <div class="pending-row" data-id="${escapeHtml(d.doctorProfileId)}">
              <div><div><span class="cell-strong">${escapeHtml(d.fullName)}</span><span class="badge badge-specialty">${escapeHtml((d.specializations || []).join(", "))}</span></div>
              <div class="cell-muted">${escapeHtml(d.city || "")} • Fee: ${Number(d.consultationFee || 0).toFixed(0)} • License: ${escapeHtml(d.licenseNumber || "—")}</div>
              <button class="inspect-link js-certificates" type="button">Inspect submitted certificates</button></div>
              <div class="pending-actions"><button class="btn btn-success js-approve" type="button">Approve Physician</button><button class="btn btn-danger-outline js-reject" type="button">Reject</button></div>
            </div>`).join("") : '<p class="empty-note">No pending credential approvals.</p>';
        activeBody.innerHTML = active.map(d => `<tr><td class="cell-strong">${escapeHtml(d.fullName)}</td><td class="cell-link">${escapeHtml((d.specializations || []).join(", "))}</td><td>${escapeHtml(d.city || "—")}</td><td class="cell-strong">${Number(d.consultationFee || 0).toFixed(0)}</td><td><span class="badge badge-active">Approved</span></td><td class="col-actions"><button class="btn btn-sm js-edit-doctor" type="button" data-id="${escapeHtml(d.doctorProfileId)}">Edit Profile</button> <button class="btn btn-sm btn-danger-outline js-suspend-doctor" type="button" data-id="${escapeHtml(d.doctorProfileId)}">Suspend</button></td></tr>`).join("") || '<tr><td colspan="6" class="cell-muted">No approved doctors.</td></tr>';
        navBadge.textContent = pending.length;
        navBadge.classList.toggle("hidden", pending.length === 0);
    }

    async function inspectCertificates(doctorId, button) {
        inspectedDoctorId = doctorId;
        button.disabled = true;
        try {
            const certificates = pageItems(await Api.get(`/api/admin/doctors/${doctorId}/certificates`));
            const body = certificates.length ? certificates.map(c => `
              <div class="certificate-row" style="display:flex;justify-content:space-between;gap:12px;align-items:center;padding:12px 0;border-bottom:1px solid #e5e7eb">
                <div><strong>${escapeHtml(c.certificateType || "Certificate")}</strong><div class="cell-muted">${escapeHtml(c.originalFileName)} • ${escapeHtml(c.reviewStatus || "Pending")}</div>${c.reviewNotes ? `<small>${escapeHtml(c.reviewNotes)}</small>` : ""}</div>
                <div style="display:flex;gap:6px;flex-wrap:wrap"><button type="button" class="btn btn-sm js-download-cert" data-id="${escapeHtml(c.id)}" data-name="${escapeHtml(c.originalFileName)}">Download</button>
                ${String(c.reviewStatus).toLowerCase().includes("pending") ? `<button type="button" class="btn btn-sm btn-success js-review-cert" data-id="${escapeHtml(c.id)}" data-decision="approve">Approve</button><button type="button" class="btn btn-sm btn-danger-outline js-review-cert" data-id="${escapeHtml(c.id)}" data-decision="reject">Reject</button>` : ""}</div>
              </div>`).join("") : '<p class="empty-note">No certificates were uploaded for this doctor.</p>';
            Modal.open({ title: "Doctor certificates", subtitle: "Review the submitted documents before approving the physician.", body, footer: '<button type="button" class="btn" data-modal-close>Close</button>' });
        } catch (err) { apiError(err); }
        finally { button.disabled = false; }
    }

    pendingList.addEventListener("click", async e => {
        const certBtn = e.target.closest(".js-certificates");
        if (certBtn) return inspectCertificates(certBtn.closest(".pending-row").dataset.id, certBtn);
        const approve = e.target.closest(".js-approve"), reject = e.target.closest(".js-reject");
        if (!approve && !reject) return;
        const row = (approve || reject).closest(".pending-row"), id = row.dataset.id;
        let reason;
        if (reject) { reason = prompt("Enter the reason for rejecting this application:") || ""; if (reason.trim().length < 3) return alert("Please enter a reason of at least 3 characters."); }
        const btn = approve || reject; btn.disabled = true;
        try { await Api.post(`/api/admin/doctors/${id}/${approve ? "approve" : "reject"}`, reject ? { reason } : {}); await load(); }
        catch (err) { btn.disabled = false; apiError(err); }
    });

    // Certificate review and secure download are delegated from the shared modal.
    document.addEventListener("click", async e => {
        const review = e.target.closest(".js-review-cert");
        if (review) {
            const reject = review.dataset.decision === "reject";
            const notes = reject ? (prompt("Reason for rejecting this certificate:") || "") : "";
            if (reject && !notes.trim()) return;
            review.disabled = true;
            try {
                const endpoint = `/api/admin/doctors/certificates/${review.dataset.id}/${reject ? "reject" : "approve"}`;
                await Api.post(endpoint, { notes });
                if (inspectedDoctorId) await inspectCertificates(inspectedDoctorId, review);
                else Modal.close();
            } catch (err) { review.disabled = false; apiError(err); }
            return;
        }
        const download = e.target.closest(".js-download-cert");
        if (!download) return;
        download.disabled = true;
        try {
            const response = await fetch(`${Api.BASE}/api/doctor-certificates/${download.dataset.id}/download`, { headers: { Authorization: `Bearer ${Auth.token()}` } });
            if (!response.ok) throw new Error(`Certificate download failed (${response.status}).`);
            const blob = await response.blob(), url = URL.createObjectURL(blob), a = document.createElement("a");
            a.href = url; a.download = download.dataset.name || "doctor-certificate"; document.body.appendChild(a); a.click(); a.remove(); URL.revokeObjectURL(url);
        } catch (err) { downloadError(err); }
        finally { download.disabled = false; }
    });

    async function editDoctorProfile(doctorId, trigger) {
        trigger.disabled = true;
        try {
            const [profile, specialtiesResult] = await Promise.all([
                Api.get(`/api/admin/doctors/${doctorId}/profile`),
                Api.get("/api/admin/specializations", { includeInactive: false })
            ]);
            const specialties = pageItems(specialtiesResult);
            const selected = new Set((profile.specializations || []).map(x => x.id));
            const body = `<form id="adminDoctorProfileForm" data-doctor-id="${escapeHtml(doctorId)}" style="display:grid;gap:12px;max-height:60vh;overflow:auto;padding:4px">
              <label>Full name<input class="input" name="fullName" required minlength="2" maxlength="160" value="${escapeHtml(profile.fullName)}"></label>
              <label>Phone number<input class="input" name="phoneNumber" type="tel" required minlength="5" maxlength="30" value="${escapeHtml(profile.phoneNumber || "")}"></label>
              <label>License number<input class="input" name="licenseNumber" required minlength="3" maxlength="50" value="${escapeHtml(profile.licenseNumber || "")}"></label>
              <label>City<input class="input" name="city" required minlength="2" maxlength="80" value="${escapeHtml(profile.city || "")}"></label>
              <label>Consultation fee<input class="input" name="consultationFee" type="number" min="0" max="100000" step="0.01" required value="${Number(profile.consultationFee || 0)}"></label>
              <label>Professional bio<textarea class="input" name="bio" maxlength="1000" rows="3">${escapeHtml(profile.bio || "")}</textarea></label>
              <fieldset style="border:1px solid #dbe2ea;border-radius:12px;padding:10px"><legend>Specializations (select at least one)</legend><div style="display:grid;grid-template-columns:repeat(2,1fr);gap:8px">${specialties.map(x => `<label style="display:flex;align-items:center;gap:8px"><input type="checkbox" name="specializationIds" value="${escapeHtml(x.id)}" ${selected.has(x.id) ? "checked" : ""}> ${escapeHtml(x.name)}</label>`).join("")}</div></fieldset>
              <button type="submit" class="btn btn-primary">Save Doctor Profile</button>
              <p id="adminDoctorProfileError" role="alert" style="color:#b42318;margin:0"></p>
            </form>`;
            Modal.open({ title: "Edit doctor profile", subtitle: "Changes are saved to the clinic's doctor profile.", body, footer: '<button type="button" class="btn" data-modal-close>Close</button>' });
        } catch (err) { apiError(err); }
        finally { trigger.disabled = false; }
    }

    document.addEventListener("submit", async e => {
        const form = e.target.closest("#adminDoctorProfileForm");
        if (!form) return;
        e.preventDefault();
        const data = new FormData(form);
        const specializationIds = data.getAll("specializationIds");
        const error = form.querySelector("#adminDoctorProfileError");
        const button = form.querySelector('button[type="submit"]');
        if (!specializationIds.length) { error.textContent = "Select at least one specialization."; return; }
        const request = {
            fullName: String(data.get("fullName") || "").trim(),
            phoneNumber: String(data.get("phoneNumber") || "").trim(),
            licenseNumber: String(data.get("licenseNumber") || "").trim(),
            city: String(data.get("city") || "").trim(),
            bio: String(data.get("bio") || "").trim() || null,
            consultationFee: Number(data.get("consultationFee")),
            specializationIds
        };
        button.disabled = true; error.textContent = "";
        try {
            await Api.put(`/api/admin/doctors/${form.dataset.doctorId}/profile`, request);
            Modal.close(); await load(); MediCare.toast("Doctor profile updated.");
        } catch (err) { error.textContent = err.message; button.disabled = false; }
    });

    activeBody.addEventListener("click", async e => {
        const edit = e.target.closest(".js-edit-doctor");
        if (edit) return editDoctorProfile(edit.dataset.id, edit);
        const btn = e.target.closest(".js-suspend-doctor");
        if (!btn) return;
        const reason = prompt("Enter a reason for suspending this doctor:") || "";
        if (reason.trim().length < 3) return alert("Please enter a reason of at least 3 characters.");
        btn.disabled = true;
        try { await Api.post(`/api/admin/doctors/${btn.dataset.id}/suspend`, { reason }); await load(); }
        catch (err) { btn.disabled = false; apiError(err); }
    });

    load();
}

/* ---------- Admin: Patient Management page ---------- */

function initPatientManagement() {
    const search = document.getElementById("patientSearch");
    if (!search) return;
    const body = document.getElementById("patientRows"), emptyRow = document.getElementById("patientEmpty");
    let patients = [];
    async function load() {
        try {
            const result = await Api.get("/api/admin/patients", { page: 1, pageSize: 100 });
            patients = pageItems(result);
            render();
        } catch (err) { apiError(err); }
    }
    function render() {
        const q = search.value.trim().toLowerCase();
        const rows = patients.filter(p => (p.fullName || "").toLowerCase().includes(q) || (p.email || "").toLowerCase().includes(q) || String(p.patientProfileId || "").toLowerCase().includes(q));
        body.innerHTML = rows.map(p => {
            let age = "—";
            if (p.dateOfBirth) { const dob = new Date(p.dateOfBirth); age = String(Math.max(0, new Date().getFullYear() - dob.getFullYear())); }
            return `<tr data-patient-row="${p.patientProfileId}"><td><div class="cell-strong">${escapeHtml(p.fullName)}</div><div class="cell-sub">${escapeHtml(String(p.patientProfileId).slice(0,8).toUpperCase())}</div></td><td>${age} yrs • ${escapeHtml(p.gender || "—")}</td><td>${escapeHtml(p.phoneNumber || "—")}</td><td class="allergy-text">${p.isActive ? "Active account" : "Inactive account"}</td><td class="col-actions"><button type="button" class="btn btn-sm js-view-patient" data-id="${p.patientProfileId}">View Profile</button> <button type="button" class="btn btn-sm js-toggle-patient" data-id="${p.patientProfileId}" data-active="${p.isActive}">${p.isActive ? "Deactivate" : "Activate"}</button></td></tr>`;
        }).join("") || '<tr><td colspan="5" class="cell-muted">No patients match your search.</td></tr>';
        if (emptyRow) emptyRow.classList.add("hidden");
    }
    search.addEventListener("input", render);
    body.addEventListener("click", async e => {
        const viewBtn = e.target.closest(".js-view-patient");
        if (viewBtn) {
            viewBtn.disabled = true;
            try {
                const p = await Api.get(`/api/admin/patients/${viewBtn.dataset.id}`);
                const age = p.dateOfBirth ? Math.max(0, new Date().getFullYear() - new Date(p.dateOfBirth).getFullYear()) : null;
                Modal.open({
                    title: escapeHtml(p.fullName || "Patient profile"),
                    subtitle: `Patient ID ${escapeHtml(String(p.patientProfileId).slice(0, 8).toUpperCase())}`,
                    body: `<div class="kv"><h4>Contact</h4><p>${escapeHtml(p.email || "No email")}<br>${escapeHtml(p.phoneNumber || "No phone number")}</p></div>
                      <div class="kv"><h4>Demographics</h4><p>${age == null ? "Age not provided" : `${age} years old`} • ${escapeHtml(p.gender || "Gender not provided")}</p></div>
                      <div class="kv"><h4>Account</h4><p>${p.isActive ? "Active" : "Inactive"} • ${p.emailConfirmed ? "Email confirmed" : "Email not confirmed"}<br>Registered: ${p.registeredAtUtc ? new Date(p.registeredAtUtc).toLocaleDateString() : "—"}</p></div>
                      <div class="kv"><h4>Appointments</h4><p>${Number(p.totalAppointments || 0)} total • ${Number(p.upcomingActiveAppointments || 0)} upcoming active</p></div>`,
                    footer: `<button type="button" class="btn btn--outline" data-modal-close>Close</button>`
                });
            } catch (err) { apiError(err); }
            finally { viewBtn.disabled = false; }
            return;
        }
        const btn = e.target.closest(".js-toggle-patient"); if (!btn) return;
        const active = btn.dataset.active === "true";
        let reason = "";
        if (active) { reason = prompt("Enter a reason for deactivating this patient:") || ""; if (reason.trim().length < 3) return alert("A reason of at least 3 characters is required."); }
        btn.disabled = true;
        try { await Api.post(`/api/admin/patients/${btn.dataset.id}/${active ? "deactivate" : "activate"}`, active ? { reason } : {}); await load(); }
        catch (err) { btn.disabled = false; apiError(err); }
    });
    load();
}

/* ---------- Admin: Specialty Management page ---------- */

function initSpecialtyManagement() {
    const form = document.getElementById("specialtyForm");
    if (!form) return;
    const body = document.getElementById("specialtyRows"), emptyRow = document.getElementById("specialtyEmpty");
    const nameInput = document.getElementById("specialtyName"), descInput = document.getElementById("specialtyDesc"), error = document.getElementById("specialtyError");
    const refreshEmpty = () => { if (emptyRow) emptyRow.classList.toggle("hidden", body.querySelectorAll(".specialty-row").length > 0); };
    async function load() {
        try {
            const rows = await Api.get("/api/admin/specializations", { includeInactive: true });
            body.innerHTML = (rows || []).map(x => `<tr class="specialty-row" data-id="${escapeHtml(x.id)}" data-name="${escapeHtml(x.name)}" data-description="${escapeHtml(x.description || "")}" data-active="${x.isActive !== false}" data-doctors="${x.doctorsCount || 0}"><td class="cell-strong">${escapeHtml(x.name)}</td><td class="cell-desc">${escapeHtml(x.description || "")}</td><td class="doctor-count">${x.doctorsCount || 0}</td><td class="col-actions"><span class="badge ${x.isActive === false ? "badge-muted" : "badge-success"}">${x.isActive === false ? "Inactive" : "Active"}</span> <button class="btn btn-sm js-edit" type="button">Edit</button> <button class="btn btn-sm js-toggle" type="button">${x.isActive === false ? "Activate" : "Deactivate"}</button> <button class="btn btn-sm btn-danger-outline js-delete" type="button">Delete</button></td></tr>`).join("") || '<tr><td colspan="4" class="cell-muted">No specialties found.</td></tr>';
            refreshEmpty();
        } catch (err) { apiError(err); }
    }
    form.addEventListener("submit", async e => {
        e.preventDefault(); error.textContent = "";
        const name = nameInput.value.trim(), description = descInput.value.trim();
        if (!name || !description) { error.textContent = "Please fill in both fields."; return; }
        const btn = form.querySelector("button[type='submit']"); btn.disabled = true;
        try { await Api.post("/api/admin/specializations", { name, description }); form.reset(); await load(); }
        catch (err) { error.textContent = err.message; }
        finally { btn.disabled = false; }
    });
    body.addEventListener("click", async e => {
        const btn = e.target.closest("button"); if (!btn) return;
        const row = btn.closest(".specialty-row"); if (!row) return;
        btn.disabled = true;
        try {
            if (btn.classList.contains("js-edit")) {
                const name = prompt("Specialty name:", row.dataset.name);
                if (name === null) return;
                const description = prompt("Specialty description:", row.dataset.description);
                if (description === null) return;
                if (name.trim().length < 2) throw new Error("Specialty name must contain at least 2 characters.");
                await Api.put(`/api/admin/specializations/${row.dataset.id}`, { name: name.trim(), description: description.trim() });
                await load();
            } else if (btn.classList.contains("js-toggle")) {
                const active = row.dataset.active === "true";
                if (!confirm(`${active ? "Deactivate" : "Activate"} ${row.dataset.name}?`)) return;
                await Api.post(`/api/admin/specializations/${row.dataset.id}/${active ? "deactivate" : "activate"}`);
                await load();
            } else if (btn.classList.contains("js-delete")) {
                if (!confirm(`Permanently delete the ${row.dataset.name} specialty? This may be blocked if it is in use.`)) return;
                await Api.del(`/api/admin/specializations/${row.dataset.id}`);
                await load();
            }
        } catch (err) { apiError(err); }
        finally { btn.disabled = false; }
    });
    load();
}

/* ---------- Admin: All Appointments page ---------- */

function initAllAppointments() {
    const search = document.getElementById("appointmentSearch");
    if (!search) return;
    const statusFilter = document.getElementById("statusFilter");
    const body = document.getElementById("appointmentRows");
    const pageInfo = document.getElementById("appointmentPageInfo");
    const prevButton = document.getElementById("appointmentPrev");
    const nextButton = document.getElementById("appointmentNext");
    const pageSize = 25;
    let appointments = [];
    let page = 1;
    let totalCount = 0;

    async function load(targetPage = page) {
        page = Math.max(1, targetPage);
        body.innerHTML = '<tr><td colspan="7" class="cell-muted">Loading appointments…</td></tr>';
        try {
            const params = { page, pageSize };
            if (statusFilter.value !== "all") params.status = statusFilter.value;
            const result = await Api.get("/api/admin/appointments", params);
            appointments = pageItems(result);
            totalCount = Number(result.totalCount ?? result.TotalCount ?? appointments.length);
            render();
        } catch (err) {
            body.innerHTML = '<tr><td colspan="7" class="cell-muted">Unable to load appointments.</td></tr>';
            if (pageInfo) pageInfo.textContent = "Appointment data unavailable";
            prevButton.disabled = true;
            nextButton.disabled = true;
            apiError(err);
        }
    }

    function render() {
        const q = search.value.trim().toLowerCase();
        const rows = appointments.filter(a =>
            `${a.id} ${a.patientName} ${a.doctorName} ${a.patientPhone || ""}`.toLowerCase().includes(q)
        );
        body.innerHTML = rows.map(a => {
            const normalizedStatus = String(a.status || "").toLowerCase();
            const canCancel = ["pending", "confirmed"].includes(normalizedStatus);
            const fee = Number(a.feeSnapshot || 0).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
            return `<tr data-id="${escapeHtml(a.id)}" data-status="${escapeHtml(a.status)}">
                <td class="cell-muted">${escapeHtml(String(a.id).slice(0,8).toUpperCase())}</td>
                <td><div class="cell-strong">${escapeHtml(a.patientName || "—")}</div><div class="cell-sub">${escapeHtml(a.patientPhone || "")}</div></td>
                <td><div class="cell-strong">${escapeHtml(a.doctorName || "—")}</div><div class="cell-sub">${escapeHtml(a.doctorCity || "—")}</div></td>
                <td>${fmtApiDate(a.startUtc)} • ${fmtApiTime(a.startUtc)}</td>
                <td>${escapeHtml(fee)}</td>
                <td><span class="badge">${escapeHtml(a.status || "Unknown")}</span></td>
                <td class="col-actions">${canCancel ? '<button class="btn btn-sm btn-danger-outline js-admin-cancel" type="button">Cancel</button>' : '<span class="cell-muted">—</span>'}</td>
            </tr>`;
        }).join("") || '<tr><td colspan="7" class="cell-muted">No appointments match your search on this page.</td></tr>';

        const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));
        if (pageInfo) pageInfo.textContent = `Page ${page} of ${pageCount} • ${totalCount.toLocaleString("en-US")} appointments total`;
        prevButton.disabled = page <= 1;
        nextButton.disabled = page >= pageCount;
    }

    body.addEventListener("click", async e => {
        const btn = e.target.closest(".js-admin-cancel");
        if (!btn) return;
        const row = btn.closest("tr");
        const reason = prompt("Reason for cancelling this appointment:", "Cancelled by clinic administrator");
        if (reason === null) return;
        const cancellationReason = reason.trim();
        if (cancellationReason.length < 3) {
            return apiError(new Error("Please provide a cancellation reason of at least 3 characters."));
        }
        if (cancellationReason.length > 300) {
            return apiError(new Error("The cancellation reason cannot exceed 300 characters."));
        }
        btn.disabled = true;
        try {
            await Api.post(`/api/appointments/${row.dataset.id}/cancel/admin`, { reason: cancellationReason });
            await load(page);
        } catch (err) {
            btn.disabled = false;
            apiError(err);
        }
    });
    search.addEventListener("input", render);
    statusFilter.addEventListener("change", () => load(1));
    prevButton?.addEventListener("click", () => load(page - 1));
    nextButton?.addEventListener("click", () => load(page + 1));
    load(1);
}

/* ---------- Admin: Clinic Settings page ---------- */

function initClinicSettings() {
    const form = document.getElementById("clinicSettingsForm");
    if (!form) return;
    const btn = form.querySelector("button[type='submit']");
    let settings = null;
    const fields = ["timeZoneId", "defaultSlotMinutes", "cancelCutoffHours", "reminderLeadHours", "minimumBookingLeadHours"];
    const fill = data => {
        settings = data;
        for (const key of fields) {
            if (form.elements[key]) form.elements[key].value = data[key] ?? "";
        }
    };
    Api.get("/api/admin/settings").then(fill).catch(apiError);
    form.addEventListener("submit", async e => {
        e.preventDefault();
        const body = {
            timeZoneId: form.elements.timeZoneId.value,
            defaultSlotMinutes: Number(form.elements.defaultSlotMinutes.value),
            cancelCutoffHours: Number(form.elements.cancelCutoffHours.value),
            reminderLeadHours: Number(form.elements.reminderLeadHours.value),
            minimumBookingLeadHours: Number(form.elements.minimumBookingLeadHours.value)
        };
        if (fields.some(key => form.elements[key].value === "" || !Number.isFinite(key === "timeZoneId" ? 1 : body[key]))) {
            return apiError(new Error("Please complete all clinic settings with valid values."));
        }
        btn.disabled = true;
        try {
            fill(await Api.put("/api/admin/settings", body));
            const original = btn.textContent;
            btn.textContent = "Settings Saved";
            setTimeout(() => { btn.textContent = original; btn.disabled = false; }, 1600);
        } catch (err) { btn.disabled = false; apiError(err); }
    });
}
