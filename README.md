# MediCare — Clinical Health Network

MediCare is a web-based healthcare management platform that connects patients, doctors, and clinic administrators. It provides patient and doctor portals backed by an ASP.NET Core Web API, with features for appointment management, medical records, prescriptions, doctor schedules, notifications, and clinic administration.

## Main Features

### Patient Portal
- Create a patient account, sign in, and manage profile information.
- Browse doctors and specializations.
- View available appointment slots and book appointments.
- View, cancel, or reschedule appointments.
- Access medical records, medical history, prescriptions, and allergies.
- Manage notification preferences and receive notifications.

### Doctor Portal
- Manage doctor profile information and professional certificates.
- Manage availability, weekly schedules, and time off.
- View appointments and patient information.
- Review patient medical records and manage prescriptions.
- Confirm, reject, complete, or otherwise update appointments.

### Admin Portal
- Manage patient and doctor accounts.
- Review doctor profiles and submitted certificates.
- Manage appointments and medical specializations.
- Configure clinic settings.
- View analytics and reports, including appointment, revenue, doctor, specialization, and patient trends.
- Monitor notification delivery and review audit logs.

### Additional Capabilities
- JWT-based authentication and role-based authorization.
- Email confirmation and password reset flows.
- In-app notifications and email notification delivery.
- A chatbot interface for common navigation and platform questions.

## Technology Stack

**Backend**
- C# and ASP.NET Core Web API (.NET 8)
- Entity Framework Core 8
- Microsoft SQL Server
- ASP.NET Core Identity
- JWT Bearer authentication
- Swagger / OpenAPI
- MailKit and MimeKit for email delivery

**Frontend**
- HTML5
- CSS3
- JavaScript (vanilla)
- Responsive, role-specific pages for patients, doctors, and administrators

## Project Structure

```text
MediCare/
├── Backend/
│   └── Backend/
│       ├── MediCare.API/       # Web API, controllers, authentication and workers
│       ├── MediCare.Data/      # EF Core entities, database context and repositories
│       ├── MediCare.Services/  # Business logic, DTOs and service interfaces
│       └── MediCare.slnx
└── Frontend/
    ├── admin/                  # Admin portal pages
    ├── doctor/                 # Doctor portal pages
    ├── patient/                # Patient portal pages
    ├── assets/                 # Images, icons and fonts
    ├── css/                    # Stylesheets
    ├── js/                     # Frontend logic and API integration
    ├── index.html
    ├── login.html
    └── register.html
```

## Prerequisites

Install the following before running the project:
- .NET 8 SDK
- Microsoft SQL Server or SQL Server LocalDB
- Visual Studio 2022 (recommended) or another .NET-compatible IDE
- A modern web browser
- Visual Studio Code with the Live Server extension (or another static web server) for the frontend

## Configuration

### 1. Database connection

The API reads the SQL Server connection string from configuration under `ConnectionStrings:MDCDefaultConnection`. The checked-in development configuration uses SQL Server LocalDB by default. Update the connection string for your local SQL Server instance when necessary.

Do not commit production connection strings, passwords, or other credentials to GitHub.

### 2. JWT settings

Configure the following values in User Secrets or environment variables:
- `Jwt:Key` — a secret key containing at least 32 bytes.
- `Jwt:Issuer` — issuer expected by the API.
- `Jwt:Audience` — audience expected by the API.
- `Jwt:AccessTokenMinutes` — token lifetime in minutes (the API validates a value between 5 and 1440).

The API project validates these settings at startup.

### 3. SMTP email settings

Email confirmation, password reset, and email notifications require SMTP configuration. Set the SMTP host, port, username, password, and sender email using User Secrets or environment variables. The current API configuration validates that the SMTP port is `587` and uses STARTTLS.

### 4. Frontend API URL

Set the API address in `Frontend/js/config.js`:

```js
window.MEDICARE_CONFIG = {
  API_BASE: "http://localhost:5083",
  DEMO_ACCOUNTS: {},
};
```

Change `API_BASE` if your API is running at a different address. Do not put real user credentials in `DEMO_ACCOUNTS` or commit them to the repository.

The API's CORS configuration must allow the origin used by your frontend development server. The supplied configuration includes common localhost development origins.

## Run Locally

### 1. Start the backend

1. Open `Backend/Backend/MediCare.slnx` in Visual Studio.
2. Verify the SQL Server connection string and required JWT and SMTP settings.
3. Apply the Entity Framework Core migrations to the configured database:

   ```bash
   dotnet ef database update --project MediCare.Data --startup-project MediCare.API
   ```

   Run the command from the backend solution directory. If the EF tool is not installed, install it with `dotnet tool install --global dotnet-ef`.
4. Set `MediCare.API` as the startup project and run it, or use:

   ```bash
   dotnet run --project MediCare.API
   ```

5. Use the API address shown by the application (the frontend configuration currently points to `http://localhost:5083`). Swagger is available when enabled by the API's development configuration.

### 2. Start the frontend

1. Open the `Frontend` folder in Visual Studio Code.
2. Start `index.html` using Live Server or another static HTTP server.
3. Make sure the server origin is allowed by the backend CORS settings.
4. Confirm that `API_BASE` in `Frontend/js/config.js` matches the running API address.
5. Open the frontend URL in your browser and use the registration or sign-in pages.

> The frontend is a static HTML/CSS/JavaScript application; it should be served over HTTP rather than opened directly as a `file://` page.

## API Areas

The API is organized around the following route groups:

| Area | Base route |
|---|---|
| Authentication | `/api/auth` |
| Doctors directory | `/api/doctors` |
| Specializations | `/api/specializations` |
| Appointments | `/api/appointments` |
| Patient profile | `/api/patients/me` |
| Medical records | `/api/medical-records` |
| Medical documents | `/api/medical-documents` |
| Prescriptions | `/api/prescriptions` |
| Notifications | `/api/notifications` |
| Doctor schedule | `/api/doctors/me` |
| Admin management | `/api/admin/...` |

For available operations and request/response schemas, refer to the API controllers and Swagger/OpenAPI documentation when the API is running.

## Security Notes

- Keep JWT signing keys, SMTP credentials, database credentials, and real account details out of source control.
- Use User Secrets or environment variables for local secrets.
- Use HTTPS and secure production configuration when deploying.
- Do not upload real patient records, certificates, or other sensitive personal data to a public repository. Review and remove any test uploads or private files before publishing.

## Project Status

This repository contains the MediCare frontend and .NET backend source code. Setup values such as database access, JWT secrets, SMTP credentials, and frontend API address must be configured for each environment before running the application.

---

**MediCare — A connected healthcare experience for patients, doctors, and clinic administrators.**
