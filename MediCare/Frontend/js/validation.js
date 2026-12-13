/* ==========================================================
   MediCare — Validation helpers (مشتركة بين login و register)
   ========================================================== */

const Validate = (() => {
  const getField = (input) => input.closest(".field");

  function setError(input, message) {
    const field = getField(input);
    if (!field) return;
    field.classList.add("has-error");
    const err = field.querySelector(".field__error");
    if (err) err.textContent = message;
    input.setAttribute("aria-invalid", "true");
  }

  function clearError(input) {
    const field = getField(input);
    if (!field) return;
    field.classList.remove("has-error");
    input.removeAttribute("aria-invalid");
  }

  function required(input, message = "This field is required") {
    if (!input.value.trim()) { setError(input, message); return false; }
    clearError(input);
    return true;
  }

  function minLength(input, min, message) {
    if (input.value.length < min) {
      setError(input, message || `Must be at least ${min} characters`);
      return false;
    }
    clearError(input);
    return true;
  }

  function email(input, message = "Enter a valid email address") {
    const ok = /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(input.value.trim());
    if (!ok) { setError(input, message); return false; }
    clearError(input);
    return true;
  }

  function matches(input, other, message = "Passwords do not match") {
    if (input.value !== other.value) { setError(input, message); return false; }
    clearError(input);
    return true;
  }

  /* قواعد الباك إند: 10 حروف على الأقل + حرف كبير + حرف صغير + رقم */
  function password(input, message) {
    const v = input.value;
    const ok = v.length >= 10 && v.length <= 100 && /[A-Z]/.test(v) && /[a-z]/.test(v) && /\d/.test(v);
    if (!ok) {
      setError(input, message || "At least 10 characters with an uppercase letter, a lowercase letter and a number");
      return false;
    }
    clearError(input);
    return true;
  }

  /* يمسح الخطأ أول ما المستخدم يكتب */
  function clearOnInput(form) {
    form.querySelectorAll(".input, .select, .textarea").forEach((el) => {
      el.addEventListener("input", () => clearError(el));
    });
  }

  return { setError, clearError, required, minLength, email, matches, password, clearOnInput };
})();