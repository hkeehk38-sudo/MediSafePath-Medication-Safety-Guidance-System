/* ==========================================================
   MediCare — Register (متربط بالـ API الحقيقي)
   Patient: POST /api/auth/register/patient            (JSON)
   Doctor : POST /api/auth/register/doctor-with-certificates  (multipart)
   بعد التسجيل لازم المستخدم يأكد الإيميل قبل ما يدخل
   ========================================================== */

(() => {
  const $ = (id) => document.getElementById(id);
  const card = $("regCard");
  const views = card.querySelectorAll(".reg-view");

  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  /* ==========================================================
     التنقل بين الـ Views
     ========================================================== */
  function showView(name) {
    views.forEach((v) => {
      const active = v.dataset.view === name;
      v.hidden = !active;
      if (active) {
        v.style.animation = "none";
        void v.offsetWidth;
        v.style.animation = "";
      }
    });
    card.querySelector(`[data-view="${name}"] h2`)?.focus({ preventScroll: true });
    card.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  function openRole(role) {
    showView(role);
    if (role === "doctor") { goToStep(1, "next"); loadSpecialties(); }
  }

  card.querySelectorAll("[data-choose]").forEach((btn) => btn.addEventListener("click", () => openRole(btn.dataset.choose)));
  card.querySelectorAll("[data-goto]").forEach((btn) => btn.addEventListener("click", () => showView(btn.dataset.goto)));

  /* ==========================================================
     Helpers: تنبيهات + أخطاء السيرفر
     ========================================================== */
  function setAlert(id, message) {
    const box = $(id);
    if (!message) { box.hidden = true; return; }
    box.textContent = message;
    box.hidden = false;
  }

  function shake() {
    card.classList.remove("anim-shake");
    void card.offsetWidth;
    card.classList.add("anim-shake");
  }

  function setLoading(btn, on, label) {
    btn.classList.toggle("is-loading", on);
    btn.disabled = on;
    btn.textContent = on ? "Submitting..." : label;
  }

  /* بيحط أخطاء الـ validation اللي رجعت من السيرفر تحت الحقول المناسبة */
  function applyServerErrors(err, fieldMap, alertId, afterFocus) {
    setAlert(alertId, err.message);

    let first = null;
    const mark = (id, msg) => {
      const input = id && $(id);
      if (!input) return;
      Validate.setError(input, msg);
      first = first || input;
    };

    if (err.errors) {
      Object.entries(err.errors).forEach(([key, msgs]) => mark(fieldMap[key.toLowerCase()], [].concat(msgs)[0]));
    }

    // رسائل التعارض (409): الإيميل أو رقم الترخيص مستخدم قبل كده
    if (err.status === 409) {
      if (/email/i.test(err.message)) mark(fieldMap.email, err.message);
      if (/licen[sc]e/i.test(err.message)) mark(fieldMap.licensenumber, err.message);
    }

    if (first && afterFocus) afterFocus(first);
    shake();
  }

  /* ==========================================================
     Validators خاصة بالصفحة
     ========================================================== */
  const rules = {
    phone(input) {
      const ok = /^\+?[\d\s()\-]{7,18}$/.test(input.value.trim());
      if (!ok) { Validate.setError(input, "Enter a valid phone number"); return false; }
      Validate.clearError(input);
      return true;
    },
    name(input) {
      const v = input.value.trim();
      if (v.length < 2) { Validate.setError(input, "Please enter your full name"); return false; }
      Validate.clearError(input);
      return true;
    },
    dob(input) {                       // اختياري، بس لو اتكتب لازم يكون في الماضي
      if (!input.value) { Validate.clearError(input); return true; }
      const d = new Date(input.value);
      const now = new Date();
      if (Number.isNaN(d.getTime()) || d >= now || now.getFullYear() - d.getFullYear() > 120) {
        Validate.setError(input, "Enter a valid date of birth");
        return false;
      }
      Validate.clearError(input);
      return true;
    },
    fee(input) {
      const n = Number(input.value);
      if (input.value === "" || Number.isNaN(n) || n < 0) {
        Validate.setError(input, "Enter a valid fee");
        return false;
      }
      Validate.clearError(input);
      return true;
    },
  };

  const allOk = (results) => results.every(Boolean);

  /* ==========================================================
     Success + resend + confetti
     ========================================================== */
  let registeredEmail = "";

  function finish(title, text, email) {
    registeredEmail = email;
    $("successTitle").textContent = title;
    $("successText").textContent = text;
    $("resendNote").hidden = true;
    showView("success");
    confetti();
  }

  $("resendBtn").addEventListener("click", async () => {
    const btn = $("resendBtn");
    btn.disabled = true;
    try {
      await Api.post("/api/auth/resend-confirmation", { email: registeredEmail }, { auth: false });
      $("resendNote").textContent = "If your account is waiting for confirmation, a new email is on its way.";
    } catch (err) {
      $("resendNote").textContent = err.message;
    }
    $("resendNote").hidden = false;
    setTimeout(() => { btn.disabled = false; }, 15000);
  });

  function confetti() {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const colors = ["#4a90d9", "#61c4d8", "#b9ddf5", "#0b7a4b", "#1d3048"];
    for (let i = 0; i < 40; i++) {
      const piece = document.createElement("span");
      piece.className = "confetti";
      piece.style.left = `${Math.random() * 100}vw`;
      piece.style.background = colors[i % colors.length];
      piece.style.animationDuration = `${2.2 + Math.random() * 1.8}s`;
      piece.style.animationDelay = `${Math.random() * 0.5}s`;
      document.body.appendChild(piece);
      piece.addEventListener("animationend", () => piece.remove());
    }
  }

  /* ==========================================================
     Patient
     ========================================================== */
  const patientForm = $("patientForm");
  const patientBtn = $("patientSubmit");
  const patientLabel = patientBtn.textContent.trim();
  Validate.clearOnInput(patientForm);

  const PATIENT_FIELDS = {
    fullname: "p-name", email: "p-email", phonenumber: "p-phone", password: "p-pass",
    confirmpassword: "p-confirm", dateofbirth: "p-dob", gender: "p-gender",
    address: "p-address", emergencycontact: "p-emergency",
  };

  $("p-dob").max = new Date().toISOString().slice(0, 10);

  patientForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    setAlert("patientAlert", "");

    const ok = allOk([
      rules.name($("p-name")),
      rules.dob($("p-dob")),
      Validate.email($("p-email")),
      rules.phone($("p-phone")),
      Validate.password($("p-pass")),
      Validate.matches($("p-confirm"), $("p-pass")),
    ]);

    if (!ok) return shake();

    const email = $("p-email").value.trim().toLowerCase();
    const body = {
      fullName: $("p-name").value.trim(),
      email,
      phoneNumber: $("p-phone").value.trim(),
      password: $("p-pass").value,
      confirmPassword: $("p-confirm").value,
      dateOfBirth: $("p-dob").value || null,
      gender: $("p-gender").value || null,
      address: $("p-address").value.trim() || null,
      emergencyContact: $("p-emergency").value.trim() || null,
    };

    setLoading(patientBtn, true, patientLabel);
    try {
      await Api.post("/api/auth/register/patient", body, { auth: false });
      finish(
        "Check your inbox",
        `We sent a confirmation link to ${email}. Confirm your email address, then sign in to book your first appointment.`,
        email
      );
    } catch (err) {
      applyServerErrors(err, PATIENT_FIELDS, "patientAlert");
    } finally {
      setLoading(patientBtn, false, patientLabel);
    }
  });

  /* ==========================================================
     Doctor: التخصصات من الـ API
     ========================================================== */
  let specialtiesState = "idle";      // idle | loading | done

  async function loadSpecialties() {
    if (specialtiesState !== "idle") return;
    specialtiesState = "loading";
    const sel = $("d-specialty");

    try {
      const list = await Api.get("/api/specializations", null, { auth: false });
      const items = Array.isArray(list) ? list : [];
      sel.innerHTML = items.length
        ? '<option value="">Select specialty</option>' + items.map((s) => `<option value="${esc(s.id)}">${esc(s.name)}</option>`).join("")
        : '<option value="">No specialties available yet</option>';
      specialtiesState = "done";
    } catch (err) {
      sel.innerHTML = '<option value="">Could not load specialties</option>';
      setAlert("doctorAlert", err.message);
      specialtiesState = "idle";      // نسمح بمحاولة تانية لما يرجع للصفحة
    }
  }

  /* ==========================================================
     Doctor wizard
     ========================================================== */
  const doctorForm = $("doctorForm");
  const doctorBtn = $("doctorSubmit");
  const doctorLabel = doctorBtn.textContent.trim();
  const panes = doctorForm.querySelectorAll(".step-pane");
  const stepLabels = document.querySelectorAll("#stepper .step");
  let currentStep = 1;

  Validate.clearOnInput(doctorForm);

  const DOCTOR_FIELDS = {
    fullname: "d-name", email: "d-email", phonenumber: "d-phone", password: "d-pass",
    confirmpassword: "d-confirm", licensenumber: "d-license", city: "d-city",
    consultationfee: "d-fee", slotminutes: "d-slot", bio: "d-bio", specializationids: "d-specialty",
  };

  function goToStep(n, direction = "next") {
    currentStep = n;

    panes.forEach((pane) => {
      const active = Number(pane.dataset.step) === n;
      pane.hidden = !active;
      pane.classList.remove("slide-next", "slide-prev");
      if (active) {
        void pane.offsetWidth;
        pane.classList.add(direction === "next" ? "slide-next" : "slide-prev");
      }
    });

    stepLabels.forEach((label, i) => {
      const step = i + 1;
      label.classList.toggle("is-active", step === n);
      label.classList.toggle("is-done", step < n);
      step === n ? label.setAttribute("aria-current", "step") : label.removeAttribute("aria-current");
    });
  }

  function validateStep(n) {
    if (n === 1) {
      return allOk([
        rules.name($("d-name")),
        Validate.required($("d-specialty"), "Select your specialty"),
        Validate.required($("d-license"), "Enter your medical license number"),
        Validate.required($("d-city"), "Enter your city"),
        rules.fee($("d-fee")),
      ]);
    }
    if (n === 2) return allOk([checkUpload("grad"), checkUpload("board")]);

    return allOk([
      Validate.email($("d-email")),
      rules.phone($("d-phone")),
      Validate.password($("d-pass")),
      Validate.matches($("d-confirm"), $("d-pass")),
    ]);
  }

  doctorForm.querySelectorAll("[data-next]").forEach((btn) =>
    btn.addEventListener("click", () => {
      setAlert("doctorAlert", "");
      if (!validateStep(currentStep)) return shake();
      goToStep(currentStep + 1, "next");
    })
  );

  doctorForm.querySelectorAll("[data-prev]").forEach((btn) =>
    btn.addEventListener("click", () => goToStep(currentStep - 1, "prev"))
  );

  /* ---------- رفع الملفات ---------- */
  const MAX_SIZE = 10 * 1024 * 1024;
  const ALLOWED = ["application/pdf", "image/jpeg", "image/png"];
  const uploads = {};

  document.querySelectorAll("[data-upload]").forEach((box) => {
    const key = box.dataset.upload;
    const input = box.querySelector('input[type="file"]');
    const nameEl = box.querySelector(".upload__name");
    const errEl = box.querySelector(".upload__error");
    uploads[key] = { file: null, box, errEl };

    const setFile = (file) => {
      errEl.textContent = "";
      box.classList.remove("has-error");
      if (!file) return;

      if (!ALLOWED.includes(file.type)) {
        errEl.textContent = "Use PDF, JPG, or PNG";
        box.classList.add("has-error");
        return;
      }
      if (file.size > MAX_SIZE) {
        errEl.textContent = "File is larger than 10MB";
        box.classList.add("has-error");
        return;
      }

      uploads[key].file = file;
      nameEl.textContent = file.name;
      box.classList.add("has-file");
    };

    box.querySelector("[data-pick]").addEventListener("click", () => input.click());
    input.addEventListener("change", () => setFile(input.files[0]));

    ["dragenter", "dragover"].forEach((ev) =>
      box.addEventListener(ev, (e) => { e.preventDefault(); box.classList.add("is-drag"); })
    );
    ["dragleave", "drop"].forEach((ev) =>
      box.addEventListener(ev, (e) => { e.preventDefault(); box.classList.remove("is-drag"); })
    );
    box.addEventListener("drop", (e) => setFile(e.dataTransfer.files[0]));
  });

  function checkUpload(key) {
    const u = uploads[key];
    if (!u.file) {
      u.errEl.textContent = "This file is required";
      u.box.classList.add("has-error");
      return false;
    }
    return true;
  }

  /* ---------- الإرسال ---------- */
  doctorForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    setAlert("doctorAlert", "");

    if (!validateStep(3)) return shake();

    const email = $("d-email").value.trim().toLowerCase();

    // multipart/form-data: أسماء الحقول لازم تطابق RegisterDoctorWithCertificatesForm بالظبط
    const fd = new FormData();
    fd.append("FullName", $("d-name").value.trim());
    fd.append("Email", email);
    fd.append("PhoneNumber", $("d-phone").value.trim());
    fd.append("Password", $("d-pass").value);
    fd.append("ConfirmPassword", $("d-confirm").value);
    fd.append("LicenseNumber", $("d-license").value.trim());
    fd.append("City", $("d-city").value.trim());
    fd.append("ConsultationFee", String(Number($("d-fee").value)));
    fd.append("SlotMinutes", $("d-slot").value);
    fd.append("SpecializationIds", $("d-specialty").value);
    const bio = $("d-bio").value.trim();
    if (bio) fd.append("Bio", bio);
    fd.append("GraduationCertificate", uploads.grad.file);
    fd.append("ProfessionalCertificate", uploads.board.file);

    setLoading(doctorBtn, true, doctorLabel);
    try {
      await Api.postForm("/api/auth/register/doctor-with-certificates", fd, { auth: false });
      finish(
        "Application submitted",
        `We sent a confirmation link to ${email}. Confirm your email; our administration will then review your credentials, and you'll be able to sign in once your application is approved.`,
        email
      );
    } catch (err) {
      applyServerErrors(err, DOCTOR_FIELDS, "doctorAlert", (input) => {
        const pane = input.closest(".step-pane");
        if (pane && Number(pane.dataset.step) !== currentStep) goToStep(Number(pane.dataset.step), "prev");
      });
    } finally {
      setLoading(doctorBtn, false, doctorLabel);
    }
  });

  /* register.html?role=doctor من الصفحة الرئيسية
     لازم يتنفذ في الآخر، بعد ما كل المتغيرات اللي فوق تتعرّف */
  const roleParam = new URLSearchParams(location.search).get("role");
  if (roleParam === "patient" || roleParam === "doctor") openRole(roleParam);
})();
