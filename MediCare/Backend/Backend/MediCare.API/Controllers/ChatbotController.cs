using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatbotController : ControllerBase
    {
        [HttpPost("ask")]
        public IActionResult Ask([FromBody] ChatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
            {
                return BadRequest(new { reply = "Please write your message.", action = (object?)null });
            }

            string userMsg = request.Message.Trim().ToLower();
            string reply;
            object? action = null;

            if (userMsg.Contains("hello") || userMsg.Contains("hi") || userMsg.Contains("hey") || userMsg.Contains("greetings") || userMsg.Contains("good morning") || userMsg.Contains("good evening"))
            {
                reply = "Hello! Welcome to MediCare. How can I assist you today?";
            }

            else if (userMsg.Contains("book") || userMsg.Contains("appointment") || userMsg.Contains("schedule") || userMsg.Contains("reserve") || userMsg.Contains("new appointment"))
            {
                reply = "You can book a new appointment through the Patient portal. Select a doctor, choose your preferred date and time, then confirm your booking.";
                action = new { type = "navigate", page = "/patient/Book-appointment.html", label = "Go to Appointment Booking Page" };
            }

            else if (userMsg.Contains("cancel") || userMsg.Contains("delete appointment") || userMsg.Contains("remove appointment") || userMsg.Contains("cancel my appointment"))
            {
                reply = "You can cancel your appointment from the My Appointments page. Select the appointment you want to cancel and provide a reason.";
                action = new { type = "navigate", page = "/patient/MyAppointments.html", label = "Go to My Appointments Page" };
            }

            else if (userMsg.Contains("reschedule") || userMsg.Contains("change date") || userMsg.Contains("move appointment") || userMsg.Contains("change time"))
            {
                reply = "You can reschedule your appointment from My Appointments. Pick a new available slot from your doctor's schedule.";
                action = new { type = "navigate", page = "/patient/MyAppointments.html", label = "Go to My Appointments Page" };
            }

            else if (userMsg.Contains("medical record") || userMsg.Contains("health record") || userMsg.Contains("patient history") || userMsg.Contains("my record") || userMsg.Contains("visit history"))
            {
                reply = "Your medical records and visit history are available in the Medical Records section of your patient account. You can view symptoms, diagnosis, and treatment notes.";
            }

            else if (userMsg.Contains("prescription") || userMsg.Contains("medicine") || userMsg.Contains("medication") || userMsg.Contains("drug") || userMsg.Contains("my prescription"))
            {
                reply = "Your active prescriptions are listed in the Prescriptions section. You can view medication names, dosage, frequency, and instructions there.";
            }

            else if (userMsg.Contains("certificate") || userMsg.Contains("doctor certificate") || userMsg.Contains("upload certificate") || userMsg.Contains("my certificates"))
            {
                reply = "You can upload your professional certificates through the Doctor portal. The admin will review and approve or reject them.";
                action = new { type = "navigate", page = "/doctor/dashboard.html", label = "Go to Doctor Dashboard" };
            }

            else if (userMsg.Contains("working hours") || userMsg.Contains("clinic hours") || userMsg.Contains("availability") || userMsg.Contains("when open") || userMsg.Contains("doctor available"))
            {
                reply = "Doctor availability varies by physician. You can view available time slots when searching for doctors on the home page.";
            }

            else if (userMsg.Contains("support") || userMsg.Contains("contact") || userMsg.Contains("help") || userMsg.Contains("assist") || userMsg.Contains("customer service"))
            {
                reply = "You can contact support through the Contact form on the website, or email the clinic support address for assistance.";
            }

            else if (userMsg.Contains("about") || userMsg.Contains("what is medicare") || userMsg.Contains("who are you") || userMsg.Contains("platform") || userMsg.Contains("what is this"))
            {
                reply = "MediCare is an integrated clinic and patient management platform connecting patients, doctors, and administrators in one secure, role-based system.";
            }

            else if (userMsg.Contains("login") || userMsg.Contains("sign in") || userMsg.Contains("account") || userMsg.Contains("password") || userMsg.Contains("sign in"))
            {
                reply = "Use the login page to sign in to your account. If you forgot your password, use the Forgot Password link to reset it via email.";
            }

            else if (userMsg.Contains("register") || userMsg.Contains("signup") || userMsg.Contains("sign up") || userMsg.Contains("create account") || userMsg.Contains("new patient"))
            {
                reply = "New patients can register through the Registration page. After registering, you must confirm your email before you can sign in.";
            }

            else if (userMsg.Contains("emergency") || userMsg.Contains("urgent") || userMsg.Contains("ambulance") || userMsg.Contains("critical") || userMsg.Contains("emergency room"))
            {
                reply = "For medical emergencies, please call emergency services immediately or visit the nearest hospital emergency department.";
            }

            else if (userMsg.Contains("notification") || userMsg.Contains("alert") || userMsg.Contains("message") || userMsg.Contains("unread"))
            {
                reply = "You can view your notifications in the Notification Center. You can also manage email, SMS, and in-app preferences in your account settings.";
            }

            else if (userMsg.Contains("doctor profile") || userMsg.Contains("my profile") || userMsg.Contains("update profile") || userMsg.Contains("edit profile"))
            {
                reply = "You can view and update your doctor profile, including license number, bio, city, and consultation fee, through the Doctor portal.";
            }

            else if (userMsg.Contains("patient profile") || userMsg.Contains("my details") || userMsg.Contains("edit patient") || userMsg.Contains("personal info"))
            {
                reply = "You can view and update your patient profile, including date of birth, gender, address, and emergency contact, through your patient account.";
            }

            else if (userMsg.Contains("specialization") || userMsg.Contains("specialty") || userMsg.Contains("doctor type") || userMsg.Contains("cardiologist") || userMsg.Contains("dentist"))
            {
                reply = "You can browse available medical specializations and find doctors by specialty from the home page or doctor directory.";
            }

            else if (userMsg.Contains("audit") || userMsg.Contains("security") || userMsg.Contains("log") || userMsg.Contains("activity"))
            {
                reply = "System activities are recorded in the Audit Log for security and compliance. This is accessible to administrators only.";
            }

            else if (userMsg.Contains("clinic setting") || userMsg.Contains("clinic info") || userMsg.Contains("slot duration") || userMsg.Contains("appointment duration"))
            {
                reply = "Clinic settings such as default slot duration, cancellation cutoff, and reminder lead time are managed by the administrator.";
            }

            else if (userMsg.Contains("change password") || userMsg.Contains("reset password") || userMsg.Contains("new password") || userMsg.Contains("update password"))
            {
                reply = "You can change your password from the Account Security panel. Your new password must be at least 10 characters and different from your current password.";
            }

            else
            {
                reply = "I'm sorry, I didn't understand your question. You can ask me about: booking appointments, cancelling or rescheduling appointments, medical records, prescriptions, doctor certificates, working hours, support, registration, login, or your profile.";
            }

            return Ok(new { reply, action });
        }
    }

    public class ChatRequest
    {
        public string Message { get; set; } = string.Empty;
    }

    public class ChatResponse
    {
        public string Reply { get; set; } = string.Empty;
        public object? Action { get; set; }
    }
}