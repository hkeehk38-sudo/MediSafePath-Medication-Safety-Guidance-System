MEDICARE — FULL PROJECT HANDOFF
================================

PROJECT STRUCTURE
-----------------
Frontend/  Static HTML, CSS and JavaScript website.
Backend/   ASP.NET Core 8 API + Services + Data projects.

LOCAL ADDRESSES
---------------
Frontend (VS Code Live Server): http://127.0.0.1:5500
Backend (Visual Studio HTTP profile): http://localhost:5083
Swagger: http://localhost:5083/swagger/index.html

IMPORTANT: KEEP THE TWO FOLDERS TOGETHER. The frontend calls the backend at
http://localhost:5083 (Frontend/js/config.js). If the backend uses another
port, change API_BASE in that file and the CORS origins in Backend/MediCare.API/appsettings.json.

EMAIL (GMAIL) - QUICK SETUP / TROUBLESHOOTING
---------------------------------------------
Easiest: run  .\SETUP-SECRETS.ps1  in PowerShell from this folder. It asks for
your Gmail + App Password and stores everything in User Secrets.

- The password MUST be a Google App Password (2-Step Verification required).
- Email links now open the pages directly:
    http://127.0.0.1:5500/confirm-email.html?email=..&token=..
    http://127.0.0.1:5500/reset-password.html?email=..&token=..
  Frontend:BaseUrl in appsettings.json must match the address Live Server uses.
- Old confirmation emails (sent before this fix) must not be reused: register again
  or use "resend confirmation" to get a fresh link.
- If no email arrives, check the Output window in Visual Studio. Send failures are
  logged ("Failed to send confirmation email ...") and the real reason is below it
  (usually AuthenticationException = wrong App Password).

BEFORE THE FINAL RUN — LOCAL BACKEND REQUIREMENTS
-------------------------------------------------
The backend uses SQL Server, JWT authentication and SMTP email delivery.
The repository intentionally does not contain passwords, JWT signing keys,
SMTP credentials, or a real administrator password.

1) Check the SQL Server connection string in:
   Backend/MediCare.API/appsettings.json
   The configured SQL Server instance must exist on this computer.

2) Configure local secrets for the API project (Visual Studio User Secrets or
   the commands below from the Backend/MediCare.API folder). Do not put real
   credentials in appsettings.json or commit them to source control.

   dotnet user-secrets set "Jwt:Key" "REPLACE_WITH_A_RANDOM_SECRET_AT_LEAST_32_BYTES"
   dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
   dotnet user-secrets set "Smtp:Port" "587"
   dotnet user-secrets set "Smtp:Username" "YOUR_EMAIL_ADDRESS"
   dotnet user-secrets set "Smtp:Password" "YOUR_EMAIL_APP_PASSWORD"
   dotnet user-secrets set "Smtp:FromEmail" "YOUR_EMAIL_ADDRESS"

   The JWT issuer and audience are already configured in appsettings.json.
   SMTP is validated when the API starts, so all required SMTP values must be
   supplied even if you only want to test sign-in or other API functions.

3) Create/enable the initial administrator account using local secrets. Choose
   the email, display name and password yourself:

   dotnet user-secrets set "AdminSeed:Enabled" "true"
   dotnet user-secrets set "AdminSeed:Email" "YOUR_ADMIN_EMAIL"
   dotnet user-secrets set "AdminSeed:FullName" "Clinic Administrator"
   dotnet user-secrets set "AdminSeed:Password" "YOUR_STRONG_ADMIN_PASSWORD"

   The administrator seed runs when the API starts. If that email already
   belongs to a non-admin account, choose a different email. If an admin with
   that email already exists, the seed leaves the account as it is.

4) If the database has not been created/updated with the project's migrations,
   run the migrations once. In Visual Studio Package Manager Console, set
   Default project to MediCare.Data and Startup project to MediCare.API, then:

   Update-Database

   Do not recreate or delete an existing database just to run the project.

FINAL STARTUP (AFTER LOCAL REQUIREMENTS ARE READY)
--------------------------------------------------
1) Open Backend/MediCare.slnx in Visual Studio.
2) Set MediCare.API as the startup project and run the HTTP profile.
3) Confirm Swagger opens at http://localhost:5083/swagger/index.html.
4) Open the Frontend folder in VS Code.
5) Start Live Server from Frontend/index.html.
6) Use the website normally. No API calls need to be pasted into the browser
   console during normal use.

ROLE WORKFLOWS
--------------
PATIENT
- Register a patient account and confirm the email.
- Sign in as Patient.
- Browse real doctors, choose a date/time, book an appointment, and manage
  appointments, profile, medical history, allergies, medical records and
  prescriptions.

DOCTOR
- Register as Doctor and submit the required graduation and professional
  certificates.
- Confirm the email.
- An administrator must approve the doctor before doctor sign-in is enabled.
- Sign in as Doctor to manage the profile, schedule, time off, appointments,
  patient visit records, uploaded documents and prescriptions.

ADMIN
- Sign in with the administrator account configured through AdminSeed above.
- Manage doctor approvals, patients, specializations, appointments, reports
  and the clinic settings currently exposed by the API.

INTEGRATION NOTES / HONEST LIMITATIONS
--------------------------------------
- The public doctor-directory search is anonymous so the home page can load
  real doctors before sign-in. Appointment booking and patient data remain
  protected by their role policies.
- The contact form has no corresponding contact-message endpoint in the
  supplied backend. It reports that it is not connected instead of displaying
  a false success message.
- The current backend settings DTO supports time zone, default slot duration,
  cancellation cutoff, reminder lead time and minimum booking lead time.
  Clinic name, support phone and conflict-policy fields are disabled in the
  settings UI because the API does not currently persist them.
- The admin patient-list endpoint does not provide allergy details, so the
  admin list does not invent or display allergy values.
- Patient medical-record list responses do not include attachment metadata;
  doctor-side document upload/download endpoints remain available.

CHECKS PERFORMED ON THE SOURCE PACKAGE
--------------------------------------
- JavaScript syntax check: all frontend .js files passed Node.js --check.
- Local HTML src/href check: no missing local references were found.
- Frontend API paths were compared with the supplied controller routes.
- A .NET build and live SQL Server/API integration test could not be run in
  this editing environment because the .NET SDK and the user's local SQL Server
  are not available here. The final run on the target computer is therefore
  still needed to verify its machine-specific secrets, database and SMTP setup.
