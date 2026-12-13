/* ==========================================================
   MediCare — إعدادات الربط بالباك إند
   ده الملف الوحيد اللي بتغيّري فيه عنوان الـ API
   ========================================================== */

window.MEDICARE_CONFIG = {
  // نفس العنوان اللي بيشتغل عليه MediCare.API (launchSettings.json):
  //   http://localhost:5083    ← بروفايل http  (ده اللي مفعّل عندك في Visual Studio)
  //   https://localhost:7284   ← بروفايل https (لو شغّلتي الـ API بيه غيّري السطر تحت)
  API_BASE: "http://localhost:5083",

  // حسابات تجريبية اختيارية لأزرار "Instant 1-click demo access" في صفحة الدخول.
  // سيبيها فاضية {} لو مفيش حسابات تجريبية، والأزرار هتختفي. مثال:
  //   DEMO_ACCOUNTS: {
  //     patient: { email: "liam@example.com", password: "Your-Password-1", label: "Demo Patient (Liam Anderson)" },
  //     doctor:  { email: "...", password: "...", label: "Demo Doctor" },
  //     admin:   { email: "...", password: "...", label: "Demo Administrator" },
  //   },
  DEMO_ACCOUNTS: {},
};
