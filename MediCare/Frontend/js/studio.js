/* ==========================================================
   MediCare — Exam & Rx Studio (متربط بالـ API)
   خطوة 1: السجل الطبي   POST/PUT /api/medical-records  +  POST /api/medical-documents
   خطوة 2: الروشتة        POST /api/prescriptions (الموعد بيتحوّل Completed مع إنشاء السجل)
   exam.html?appt=<appointmentId>
   ========================================================== */

(() => {
  if (!Auth.require("Doctor")) return;
  const $ = (id) => document.getElementById(id);

  /* أدوية مرتبطة بكل حساسية دوائية (للتحذير قبل النشر) */
  const CROSS = {
    penicillin: ["penicillin", "amoxicillin", "ampicillin", "amoxil", "augmentin"],
    aspirin: ["aspirin", "acetylsalicylic"],
    "sulfa drugs": ["sulfa", "sulfamethoxazole", "trimethoprim", "bactrim"],
    sulfa: ["sulfa", "sulfamethoxazole", "trimethoprim", "bactrim"],
    iodine: ["iodine", "povidone", "betadine"],
  };

  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const asUtc = (s) => (/Z$|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);
  const toLocal = (utc) => new Date(asUtc(utc));
  const pad = (n) => String(n).padStart(2, "0");
  const isoDay = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
  const addDays = (d, n) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
  const fmtDate = (d) => d.toLocaleDateString("en-US", { month: "short", day: "numeric", year: "numeric" });
  const fmtTime = (d) => d.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" });
  const fail = (err) => MediCare.toast(err.message || "Something went wrong", "error");

  /* ---------- الحالة ---------- */
  let appt = null;          // AppointmentSummaryDto
  let patient = null;       // DoctorPatientSummaryDto
  let profile = null;       // DoctorProfileDto
  let recordId = null;      // id السجل الطبي لو اتعمل قبل كده
  let recordDetails = null; // التفاصيل والروشتات المرتبطة بالسجل
  let uploadedDocs = [];    // مستندات اترفعت على السيرفر
  let pendingFiles = [];    // ملفات لسه هتترفع مع الحفظ
  let meds = [];
  let published = false;
  let step = 1;

  const emptyMed = () => ({ name: "", dose: "", freq: "", duration: "", notes: "" });
  const draftKey = () => `medicare.rxdraft.${appt.id}`;

  function showEmpty(message) {
    $("emptyMsg").textContent = message;
    $("studioEmpty").hidden = false;
    $("studioMain").hidden = true;
  }

  /* ==========================================================
     التحميل
     ========================================================== */
  async function findAppointment() {
    const wanted = new URLSearchParams(location.search).get("appt");
    const today = new Date();
    const page = await Api.get("/api/appointments/doctor/search", {
      From: isoDay(addDays(today, -60)), To: isoDay(addDays(today, 90)), PageSize: 100,
    });
    const items = page.items || [];

    if (wanted) return items.find((a) => a.id === wanted) || null;
    return items.filter((a) => a.status === "Confirmed").sort((a, b) => toLocal(a.startUtc) - toLocal(b.startUtc))[0] || null;
  }

  async function init() {
    $("studioMain").hidden = true;

    try {
      [appt, profile] = await Promise.all([findAppointment(), Api.get("/api/doctors/me/profile")]);
    } catch (err) {
      return showEmpty(err.message);
    }

    if (!appt) return showEmpty("No appointment was found. Pick a confirmed visit from your schedule.");
    if (appt.status === "Pending") return showEmpty("This appointment is still pending. Confirm it from your schedule before starting the visit.");
    if (!["Confirmed", "Completed"].includes(appt.status)) return showEmpty(`This appointment is ${appt.status.toLowerCase()} and can't be examined.`);

    const [summary, history, mine] = await Promise.all([
      Api.get(`/api/doctors/me/patients/${appt.patientProfileId}/summary`).catch(() => null),
      Api.get(`/api/medical-records/patients/${appt.patientProfileId}`, { Page: 1, PageSize: 6 }).catch(() => ({ items: [] })),
      Api.get("/api/medical-records/doctor", { patientProfileId: appt.patientProfileId, Page: 1, PageSize: 100 }).catch(() => ({ items: [] })),
    ]);

    patient = summary || { fullName: appt.patientName, age: null, gender: null, medicalHistorySummary: "", allergies: [] };

    // لو فيه سجل لنفس الموعد قبل كده نكمل عليه بدل ما نعمل واحد جديد
    const existing = (mine.items || mine.Items || []).find((r) => r.appointmentId === appt.id);
    if (existing) {
      recordId = existing.id;
      recordDetails = await Api.get(`/api/medical-records/${recordId}`).catch(() => null);
      if (!recordDetails) return showEmpty("The existing medical record could not be loaded. Refresh the page or contact the administrator before issuing a prescription.");
      uploadedDocs = recordDetails.documents || [];
    }

    // Creating a medical record completes the appointment in the backend. A completed visit
    // with no prescription is recoverable here, so the doctor can retry a failed prescription.
    if (appt.status === "Completed" && !recordDetails) {
      return showEmpty("This visit is completed, but its medical record is unavailable.");
    }
    if (recordDetails?.prescriptions?.length) {
      return showEmpty("A prescription already exists for this medical record. Use Prescription Management to cancel or supersede it.");
    }

    renderHeader();
    renderSide((history.items || []).filter((r) => r.appointmentId !== appt.id));
    fillForm(recordDetails);
    loadMeds();

    $("studioMain").hidden = false;
    renderFiles();
    renderMeds();
  }

  /* ==========================================================
     Header + اللوحة الجانبية
     ========================================================== */
  const apptCode = () => `APT-${String(appt.id).slice(0, 8).toUpperCase()}`;
  const patientCode = () => `PT-${String(appt.patientProfileId).slice(0, 8).toUpperCase()}`;

  function renderHeader() {
    const start = toLocal(appt.startUtc);
    const bits = [patient.age != null ? `Age ${patient.age}` : null, patient.gender || null, `ID #${patientCode()}`].filter(Boolean);

    $("encMeta").textContent = `Appt #${apptCode()} \u2022 ${fmtDate(start)}`;
    $("encPatient").innerHTML = `Patient: ${esc(patient.fullName)} <small>(${esc(bits.join(" \u2022 "))})</small>`;
    $("linkedNote").textContent = `Linked automatically to Patient #${patientCode()}, ${profile?.fullName || "your account"}, and Visit Date ${fmtDate(start)}.`;

    if (start > new Date()) {
      $("startNotice").textContent = `This appointment starts on ${fmtDate(start)} at ${fmtTime(start)}. The system lets you save a medical record only after the appointment has started.`;
      $("startNotice").hidden = false;
    }
  }

  function renderSide(records) {
    const allergies = patient.allergies || [];

    $("alertCard").innerHTML = allergies.length
      ? `<h2>&#9888; Active Allergies &amp; Contraindications</h2>
         <div class="tag-list">${allergies.map((a) => `<span class="tag">&#9888; ${esc(a.allergen)}${a.reaction ? ` (${esc(a.reaction)})` : ""}</span>`).join("")}</div>`
      : `<h2>&#10003; No known allergies recorded</h2>`;
    $("alertCard").classList.toggle("alert-card--clear", !allergies.length);

    $("vitals").innerHTML = `
      <div class="vital"><small>Age</small><strong>${patient.age ?? "—"}</strong></div>
      <div class="vital"><small>Gender</small><strong>${esc(patient.gender || "—")}</strong></div>
      <div class="vital vital--hr"><small>Allergies</small><strong>${allergies.length}</strong></div>`;

    $("sumConditions").textContent = patient.medicalHistorySummary || "No medical history provided.";

    $("recordsList").innerHTML = records.length
      ? records.map((r) => `
          <div class="record">
            <header>${esc(r.diagnosis)} <span>${fmtDate(toLocal(r.createdAtUtc))}</span></header>
            <p>${esc(r.doctorName)}</p>
          </div>`).join("")
      : `<p class="empty-note">No prior medical records on file.</p>`;
  }

  /* ==========================================================
     الخطوة 1: السجل الطبي
     ========================================================== */
  const fields = { symptoms: $("f-symptoms"), diagnosis: $("f-diagnosis"), exam: $("f-exam"), plan: $("f-plan") };
  Object.values(fields).forEach((el) => el.addEventListener("input", () => Validate.clearError(el)));

  /* الباك إند عنده TreatmentNotes واحد، فبنجمع الفحص والخطة فيه ونفصلهم لما نفتح تاني */
  const joinNotes = () => `Physical examination:\n${fields.exam.value.trim()}\n\nTreatment plan:\n${fields.plan.value.trim()}`;

  function splitNotes(text) {
    const m = String(text || "").match(/^Physical examination:\n([\s\S]*?)\n\nTreatment plan:\n([\s\S]*)$/);
    return m ? { exam: m[1], plan: m[2] } : { exam: "", plan: String(text || "") };
  }

  function fillForm(details) {
    if (!details) return;
    const { exam, plan } = splitNotes(details.treatmentNotes);
    fields.symptoms.value = details.symptoms;
    fields.diagnosis.value = details.diagnosis;
    fields.exam.value = exam;
    fields.plan.value = plan;
  }

  const recordAlert = (msg) => { $("recordAlert").textContent = msg || ""; $("recordAlert").hidden = !msg; };

  /* ---------- المرفقات ---------- */
  const MAX_SIZE = 10 * 1024 * 1024;

  function renderFiles() {
    const uploaded = uploadedDocs.map((d, i) => `
      <span class="file-chip"><span>${esc(d.originalFileName)}</span> <span class="ok">&#10003;</span>
        <button type="button" data-remove-doc="${i}" aria-label="Delete ${esc(d.originalFileName)}">&times;</button></span>`);
    const pending = pendingFiles.map((f, i) => `
      <span class="file-chip file-chip--pending"><span>${esc(f.name)}</span> <span class="ok">&#8226;</span>
        <button type="button" data-remove-pending="${i}" aria-label="Remove ${esc(f.name)}">&times;</button></span>`);
    $("fileList").innerHTML = uploaded.concat(pending).join("");
  }

  document.querySelectorAll("[data-attach]").forEach((btn) =>
    btn.addEventListener("click", () => $(`file-${btn.dataset.attach}`).click())
  );

  ["lab", "xray", "doc"].forEach((kind) => {
    $(`file-${kind}`).addEventListener("change", (e) => {
      [...e.target.files].forEach((f) => {
        if (f.size > MAX_SIZE) return MediCare.toast(`${f.name} is larger than 10MB`, "error");
        if (!pendingFiles.some((p) => p.name === f.name && p.size === f.size)) pendingFiles.push(f);
      });
      e.target.value = "";
      renderFiles();
    });
  });

  $("fileList").addEventListener("click", async (e) => {
    const pend = e.target.closest("[data-remove-pending]");
    if (pend) { pendingFiles.splice(Number(pend.dataset.removePending), 1); renderFiles(); return; }

    const doc = e.target.closest("[data-remove-doc]");
    if (!doc) return;
    const d = uploadedDocs[Number(doc.dataset.removeDoc)];
    doc.disabled = true;
    try {
      await Api.del(`/api/medical-documents/${d.id}`);
      uploadedDocs = uploadedDocs.filter((x) => x.id !== d.id);
      renderFiles();
    } catch (err) { doc.disabled = false; fail(err); }
  });

  async function uploadPending() {
    const left = [];
    for (const file of pendingFiles) {
      const fd = new FormData();
      fd.append("PatientProfileId", appt.patientProfileId);
      fd.append("MedicalRecordId", recordId);
      fd.append("File", file);
      try { uploadedDocs.push(await Api.postForm("/api/medical-documents", fd)); }
      catch (err) { left.push(file); MediCare.toast(`${file.name}: ${err.message}`, "error"); }
    }
    pendingFiles = left;
    renderFiles();
  }

  /* ---------- حفظ السجل ---------- */
  let saving = false;

  async function saveRecord(quiet) {
    if (saving) return false;
    recordAlert("");

    const msgs = { symptoms: "Please describe the presenting symptoms", diagnosis: "Please enter the primary diagnosis", exam: "Please add your examination notes", plan: "Please add the treatment plan" };
    const ok = Object.entries(fields).map(([k, el]) => Validate.required(el, msgs[k])).every(Boolean);

    if (!ok) {
      MediCare.toast("Please complete the required fields", "error");
      document.querySelector(".field.has-error .textarea")?.focus();
      return false;
    }

    saving = true;
    const body = { symptoms: fields.symptoms.value.trim(), diagnosis: fields.diagnosis.value.trim(), treatmentNotes: joinNotes() };

    try {
      if (recordId) {
        recordDetails = await Api.put(`/api/medical-records/${recordId}`, body);
      } else {
        recordDetails = await Api.post("/api/medical-records", { appointmentId: appt.id, ...body });
        recordId = recordDetails.id;
        // MedicalRecordService.CreateAsync changes Confirmed -> Completed atomically.
        appt.status = "Completed";
      }

      await uploadPending();
      if (!quiet) MediCare.toast("Medical record saved");
      return true;
    } catch (err) {
      recordAlert(err.message);
      fail(err);
      return false;
    } finally {
      saving = false;
    }
  }

  $("recordForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const btn = e.currentTarget.querySelector('button[type="submit"]');
    btn.disabled = true;
    if (await saveRecord(false)) showStep(2);
    btn.disabled = false;
  });

  /* ==========================================================
     التنقل بين الخطوتين
     ========================================================== */
  function showStep(n) {
    const dir = n > step ? "slide-right" : "slide-left";
    step = n;

    document.querySelectorAll(".step-view").forEach((s) => {
      const on = Number(s.dataset.step) === n;
      s.hidden = !on;
      s.classList.remove("slide-left", "slide-right");
      if (on) { void s.offsetWidth; s.classList.add(dir); }
    });

    document.querySelectorAll(".steps-toggle .step-btn").forEach((b) => {
      const on = Number(b.dataset.go) === n;
      b.classList.toggle("is-active", on);
      on ? b.setAttribute("aria-current", "step") : b.removeAttribute("aria-current");
    });

    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  document.querySelectorAll("[data-go]").forEach((btn) =>
    btn.addEventListener("click", async () => {
      const n = Number(btn.dataset.go);
      if (n === step) return;
      if (n === 2 && !(await saveRecord(true))) return;
      showStep(n);
    })
  );

  /* ==========================================================
     الخطوة 2: الأدوية
     ========================================================== */
  const medList = $("medList");

  function loadMeds() {
    try {
      const saved = JSON.parse(localStorage.getItem(draftKey()));
      if (Array.isArray(saved) && saved.length) { meds = saved; return; }
    } catch (_) { /* تجاهل */ }
    meds = [emptyMed()];
  }

  function medBlock(m, i) {
    return `
      <div class="med" data-i="${i}">
        <div class="med__head">
          <h3>Medication #${i + 1}</h3>
          ${meds.length > 1 ? `<button type="button" class="link-danger" data-remove-med="${i}">Remove</button>` : ""}
        </div>
        <div class="form-row form-row--2">
          <div class="field"><label class="field__label">Medication Name</label>
            <input class="input" data-field="name" value="${esc(m.name)}" placeholder="e.g., Magnesium Glycinate" maxlength="150"><span class="field__error"></span></div>
          <div class="field"><label class="field__label">Dosage</label>
            <input class="input" data-field="dose" value="${esc(m.dose)}" placeholder="e.g., 200 mg" maxlength="80"><span class="field__error"></span></div>
        </div>
        <div class="form-row form-row--2">
          <div class="field"><label class="field__label">Frequency / Repetitions</label>
            <input class="input" data-field="freq" value="${esc(m.freq)}" placeholder="e.g., Once daily (Evening)" maxlength="80"><span class="field__error"></span></div>
          <div class="field"><label class="field__label">Duration (days)</label>
            <input class="input" data-field="duration" type="number" min="1" max="365" value="${esc(m.duration)}" placeholder="e.g., 30"><span class="field__error"></span></div>
        </div>
        <div class="field"><label class="field__label">Additional Instructions</label>
          <input class="input" data-field="notes" value="${esc(m.notes)}" placeholder="e.g., Take with water after meals" maxlength="300"></div>
      </div>`;
  }

  function renderMeds() {
    medList.innerHTML = meds.map(medBlock).join("");
    renderPreview();
  }

  medList.addEventListener("input", (e) => {
    const field = e.target.dataset.field;
    const block = e.target.closest(".med");
    if (!field || !block) return;
    meds[Number(block.dataset.i)][field] = e.target.value;
    Validate.clearError(e.target);
    renderPreview();
  });

  medList.addEventListener("click", (e) => {
    const btn = e.target.closest("[data-remove-med]");
    if (!btn) return;
    btn.closest(".med").classList.add("is-removing");
    setTimeout(() => { meds.splice(Number(btn.dataset.removeMed), 1); renderMeds(); }, 280);
  });

  $("addMed").addEventListener("click", () => {
    meds.push(emptyMed());
    renderMeds();
    medList.querySelector(".med:last-child [data-field='name']").focus();
  });

  /* ---------- فحص تعارض الدوا مع الحساسية ---------- */
  function findConflicts() {
    const found = [];
    (patient.allergies || []).forEach((al) => {
      const key = String(al.allergen).toLowerCase();
      const keys = CROSS[key] || [key];
      meds.forEach((m) => {
        const n = m.name.toLowerCase();
        if (n && keys.some((k) => n.includes(k))) found.push({ allergy: al.allergen, med: m.name.trim() });
      });
    });
    return found;
  }

  /* ---------- المعاينة الحية ---------- */
  function renderPreview() {
    const conflicts = findConflicts();
    const bad = new Set(conflicts.map((c) => c.med));
    const spec = profile?.specializations?.[0]?.name || "Physician";
    const drugAllergies = (patient.allergies || []).filter((a) => CROSS[String(a.allergen).toLowerCase()]).map((a) => a.allergen);

    const allergyLine = conflicts.length
      ? `<strong class="bad">&#9888; Conflict: ${esc([...new Set(conflicts.map((c) => c.allergy))].join(", "))}</strong>`
      : `<strong>${drugAllergies.length ? `${esc(drugAllergies.join(", "))} Avoided &#10003;` : "No drug allergies &#10003;"}</strong>`;

    const items = meds.filter((m) => m.name.trim());

    $("rxPreview").innerHTML = `
      <div class="rx__head">
        <span class="rx__brand"><span class="logo__mark">+</span> MediCare Official Rx</span>
        <small>Live Document Preview</small>
      </div>
      <div class="rx__body">
        <div class="rx__row">
          <div><strong>${esc(profile?.fullName || "Doctor")}</strong>${esc(spec)} Specialist &bull; License #${esc(profile?.licenseNumber || "—")}</div>
          <div class="right"><strong>Date: ${fmtDate(new Date())}</strong>Rx ID: assigned on publish</div>
        </div>

        <div class="rx__patient">
          <div>Patient Name<strong>${esc(patient.fullName)}</strong></div>
          <div class="right">Allergy Check${allergyLine}</div>
        </div>

        <h3 class="rx__title">&#8478; Prescribed Medications</h3>
        <div class="rx__meds">
          ${items.length ? items.map((m, i) => {
            const title = `${i + 1}. ${esc(m.name.trim())}${m.dose.trim() ? ` (${esc(m.dose.trim())})` : ""}`;
            const detail = [m.freq.trim(), m.notes.trim()].filter(Boolean).map(esc).join(" &bull; ");
            return `<div class="rx-med ${bad.has(m.name.trim()) ? "rx-med--bad" : ""}">
                <header>${title}<span>${m.duration ? `${esc(m.duration)} Days` : ""}</span></header>
                ${detail ? `<p>${detail}</p>` : ""}
              </div>`;
          }).join("") : `<p class="rx__empty">Add a medication to see it appear here.</p>`}
        </div>

        <div class="rx__foot">
          <div>Digitally signed via MediCare EHR.<br>Valid at all licensed pharmacies.</div>
          <div class="rx__sign"><strong>${esc((profile?.fullName || "Doctor").replace(/^(dr\.?\s*)/i, "Dr. "))}</strong><small>Verified Digital Signature</small></div>
        </div>
      </div>`;

    const banner = $("conflictBanner");
    if (conflicts.length) {
      banner.innerHTML = conflicts.map((c) => `&#9888; <strong>${esc(c.med)}</strong> conflicts with the recorded <strong>${esc(c.allergy)}</strong> allergy.`).join("<br>");
      banner.hidden = false;
    } else {
      banner.hidden = true;
    }
  }

  /* ==========================================================
     Save draft + Publish
     ========================================================== */
  $("saveDraft").addEventListener("click", () => {
    // الباك إند مفيهوش مسودات، فالمسودة بتتحفظ في المتصفح بس
    try { localStorage.setItem(draftKey(), JSON.stringify(meds)); MediCare.toast("Draft saved on this device"); }
    catch (_) { MediCare.toast("Couldn't save the draft", "error"); }
  });

  function validateMeds() {
    let ok = true;
    let firstBad = null;

    medList.querySelectorAll(".med").forEach((block) => {
      block.querySelectorAll("[data-field]").forEach((input) => {
        const f = input.dataset.field;
        if (f === "notes") return;

        let good;
        if (f === "duration") {
          const n = Number(input.value);
          good = Number.isInteger(n) && n >= 1 && n <= 365;
          good ? Validate.clearError(input) : Validate.setError(input, "Enter days (1–365)");
        } else {
          good = Validate.required(input, "Required");
        }
        if (!good) { ok = false; firstBad = firstBad || input; }
      });
    });

    if (!ok) { MediCare.toast("Complete all medication details", "error"); firstBad.focus(); }
    return ok;
  }

  async function doPublish(btn) {
    btn.disabled = true;
    try {
      if (!recordId && !(await saveRecord(true))) return;

      if (recordDetails?.prescriptions?.length) {
        throw new Error("A prescription already exists for this medical record. Use Prescription Management to supersede it.");
      }

      const createdPrescription = await Api.post("/api/prescriptions", {
        medicalRecordId: recordId,
        instructions: null,
        items: meds.map((m) => ({
          medicationName: m.name.trim(),
          dosage: m.dose.trim(),
          frequency: m.freq.trim(),
          durationDays: Number(m.duration),
          instructions: m.notes.trim() || null,
        })),
      });
      recordDetails = recordDetails || {};
      recordDetails.prescriptions = [createdPrescription];

      let completionNote = "";
      // Creating the medical record already completes the appointment. Only call the
      // completion endpoint for a legacy/existing record whose appointment is still Confirmed.
      if (appt.status !== "Completed") {
        try {
          await Api.post(`/api/appointments/${appt.id}/complete`);
          appt.status = "Completed";
        } catch (err) {
          completionNote = `The prescription was saved, but the visit status could not be updated: ${err.message}`;
        }
      }

      try { localStorage.removeItem(draftKey()); } catch (_) { /* تجاهل */ }
      published = true;

      Modal.open({
        title: "Prescription published",
        subtitle: esc(patient.fullName),
        body: `<p>The prescription was issued to <strong>${esc(patient.fullName)}</strong>${completionNote ? "." : " and the visit has been marked as completed."}</p>
               ${completionNote ? `<div class="form-alert">${esc(completionNote)}</div>` : ""}`,
        footer: `<a href="dashboard.html" class="btn btn--primary">Back to Doctor Schedule</a>`,
      });
    } catch (err) {
      fail(err);
    } finally {
      btn.disabled = false;
    }
  }

  $("publishBtn").addEventListener("click", (e) => {
    const btn = e.currentTarget;
    if (!validateMeds()) return;

    const conflicts = findConflicts();
    if (conflicts.length) {
      Modal.open({
        title: "Allergy conflict detected",
        subtitle: esc(patient.fullName),
        body: `<div class="form-alert">${conflicts.map((c) => `&#9888; <strong>${esc(c.med)}</strong> conflicts with the recorded <strong>${esc(c.allergy)}</strong> allergy.`).join("<br>")}</div>
               <p>Review the medication list before sending. You can still publish if this is clinically justified.</p>`,
        footer: `
          <button type="button" class="btn btn--outline" data-modal-close>Go Back &amp; Edit</button>
          <button type="button" class="btn btn--reject" id="overrideBtn">Override &amp; Publish</button>`,
      });
      $("overrideBtn").addEventListener("click", () => { Modal.close(); doPublish(btn); });
      return;
    }

    doPublish(btn);
  });

  // بعد ما الدكتور يقفل رسالة النجاح يرجع للجدول
  Modal.el.addEventListener("close", () => { if (published) location.href = "dashboard.html"; });

  init();
})();
