
const API_BASE = 'https://localhost:7284'; 

const MEDI_KNOWLEDGE = [
    { keywords: ['hello', 'hi', 'hey', 'greetings', 'good morning', 'good evening'],
      answer: 'Hello! Welcome to MediCare. How can I assist you today?',
      action: null },
    { keywords: ['book', 'appointment', 'schedule', 'reserve', 'new appointment'],
      answer: 'You can book a new appointment through the Patient portal. Select a doctor, choose your preferred date and time, then confirm your booking.',
      action: { page: '/patient/Book-appointment.html', label: 'Go to Appointment Booking Page' } },
    { keywords: ['cancel', 'delete appointment', 'remove appointment', 'cancel my appointment'],
      answer: 'You can cancel your appointment from the My Appointments page. Select the appointment you want to cancel and provide a reason.',
      action: { page: '/patient/MyAppointments.html', label: 'Go to My Appointments Page' } },
    { keywords: ['reschedule', 'change date', 'move appointment', 'change time'],
      answer: 'You can reschedule your appointment from My Appointments. Pick a new available slot from your doctor\'s schedule.',
      action: { page: '/patient/MyAppointments.html', label: 'Go to My Appointments Page' } },
    { keywords: ['medical record', 'health record', 'patient history', 'my record', 'visit history'],
      answer: 'Your medical records and visit history are available in the Medical Records section of your patient account. You can view symptoms, diagnosis, and treatment notes.',
      action: null },
    { keywords: ['prescription', 'medicine', 'medication', 'drug', 'my prescription'],
      answer: 'Your active prescriptions are listed in the Prescriptions section. You can view medication names, dosage, frequency, and instructions there.',
      action: null },
    { keywords: ['certificate', 'doctor certificate', 'upload certificate', 'my certificates'],
      answer: 'You can upload your professional certificates through the Doctor portal. The admin will review and approve or reject them.',
      action: { page: '/doctor/dashboard.html', label: 'Go to Doctor Dashboard' } },
    { keywords: ['working hours', 'clinic hours', 'availability', 'when open', 'doctor available'],
      answer: 'Doctor availability varies by physician. You can view available time slots when searching for doctors on the home page.',
      action: null },
    { keywords: ['support', 'contact', 'help', 'assist', 'customer service'],
      answer: 'You can contact support through the Contact form on the website, or email the clinic support address for assistance.',
      action: null },
    { keywords: ['about', 'what is medicare', 'who are you', 'platform', 'what is this'],
      answer: 'MediCare is an integrated clinic and patient management platform connecting patients, doctors, and administrators in one secure, role-based system.',
      action: null },
    { keywords: ['login', 'sign in', 'account', 'password', 'sign in'],
      answer: 'Use the login page to sign in to your account. If you forgot your password, use the Forgot Password link to reset it via email.',
      action: null },
    { keywords: ['register', 'signup', 'sign up', 'create account', 'new patient'],
      answer: 'New patients can register through the Registration page. After registering, you must confirm your email before you can sign in.',
      action: null },
    { keywords: ['emergency', 'urgent', 'ambulance', 'critical', 'emergency room'],
      answer: 'For medical emergencies, please call emergency services immediately or visit the nearest hospital emergency department.',
      action: null },
    { keywords: ['notification', 'alert', 'message', 'unread'],
      answer: 'You can view your notifications in the Notification Center. You can also manage email, SMS, and in-app preferences in your account settings.',
      action: null },
    { keywords: ['doctor profile', 'my profile', 'update profile', 'edit profile'],
      answer: 'You can view and update your doctor profile, including license number, bio, city, and consultation fee, through the Doctor portal.',
      action: null },
    { keywords: ['patient profile', 'my details', 'edit patient', 'personal info'],
      answer: 'You can view and update your patient profile, including date of birth, gender, address, and emergency contact, through your patient account.',
      action: null },
    { keywords: ['specialization', 'specialty', 'doctor type', 'cardiologist', 'dentist'],
      answer: 'You can browse available medical specializations and find doctors by specialty from the home page or doctor directory.',
      action: null },
    { keywords: ['audit', 'security', 'log', 'activity'],
      answer: 'System activities are recorded in the Audit Log for security and compliance. This is accessible to administrators only.',
      action: null },
    { keywords: ['clinic setting', 'clinic info', 'slot duration', 'appointment duration'],
      answer: 'Clinic settings such as default slot duration, cancellation cutoff, and reminder lead time are managed by the administrator.',
      action: null },
    { keywords: ['change password', 'reset password', 'new password', 'update password'],
      answer: 'You can change your password from the Account Security panel. Your new password must be at least 10 characters and different from your current password.',
      action: null }
];

function mediFindAnswer(text) {
    const lower = text.toLowerCase();
    for (const item of MEDI_KNOWLEDGE) {
        for (const kw of item.keywords) {
            if (lower.includes(kw.toLowerCase())) return item;
        }
    }
    return null;
}


async function sendToBackend(message) {
    const res = await fetch(`${API_BASE}/api/chatbot/ask`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ message })
    });
    if (!res.ok) throw new Error('Backend error');
    return await res.json();
}

document.addEventListener('DOMContentLoaded', () => {
    const toggle = document.getElementById('medi-chat-toggle');
    const box = document.getElementById('medi-chat-box');
    const close = document.getElementById('medi-chat-close');
    const messages = document.getElementById('medi-chat-messages');
    const input = document.getElementById('medi-chat-input');
    const send = document.getElementById('medi-chat-send');

    toggle.addEventListener('click', () => box.classList.toggle('open'));
    close.addEventListener('click', () => box.classList.remove('open'));

    function addMsg(text, cls, html = false) {
        const div = document.createElement('div');
        div.className = 'msg ' + cls;
        if (html) div.innerHTML = text; else div.textContent = text;
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
    }

    function showConsent(action) {
        const div = document.createElement('div');
        div.className = 'consent-btns';
        const yes = document.createElement('button');
        yes.className = 'yes';
        yes.textContent = 'Yes, take me there';
        yes.onclick = () => { window.location.href = action.page; };
        const no = document.createElement('button');
        no.className = 'no';
        no.textContent = 'No, thanks';
        no.onclick = () => { addMsg('Action cancelled. Ask me something else?', 'bot'); };
        div.appendChild(yes);
        div.appendChild(no);
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
    }

    async function handleUser() {
        const text = input.value.trim();
        if (!text) return;
        addMsg(text, 'user');
        input.value = '';

        const typing = document.createElement('div');
        typing.className = 'msg bot typing';
        typing.textContent = 'Typing...';
        messages.appendChild(typing);
        messages.scrollTop = messages.scrollHeight;

        try {

            const backend = await sendToBackend(text);
            typing.remove();

            addMsg(backend.reply, 'bot');


            if (backend.action) {
                showConsent(backend.action);
            }
        } catch (err) {
            typing.remove();
            const local = mediFindAnswer(text);
            if (local) {
                addMsg(local.answer, 'bot');
                if (local.action) showConsent(local.action);
            } else {
                addMsg('Sorry, the service is not available at the moment. Try again later.', 'bot');
            }
        }
    }

    send.addEventListener('click', handleUser);
    input.addEventListener('keypress', (e) => { if (e.key === 'Enter') handleUser(); });
});