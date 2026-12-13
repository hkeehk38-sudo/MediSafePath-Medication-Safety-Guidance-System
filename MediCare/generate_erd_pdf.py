#!/usr/bin/env python3
"""
MediCare Database ERD PDF Generator
Creates a professional, organized ERD PDF with all 21 tables.
"""
from fpdf import FPDF
import os

class ERDPDF(FPDF):
    def __init__(self):
        super().__init__(orientation='P', unit='mm', format='A4')
        self.set_auto_page_break(auto=True, margin=15)
        self.set_margins(15, 15, 15)
        self.W = 210
        self.H = 297

    def header(self):
        if self.page_no() > 1:
            self.set_font('Helvetica', 'B', 10)
            self.set_text_color(184, 134, 11)
            self.cell(0, 8, 'MediCare - Database ERD Diagram', new_x='LMARGIN', new_y='NEXT', align='C')
            self.set_font('Helvetica', '', 8)
            self.set_text_color(100, 116, 139)
            self.cell(0, 5, 'Integrated Clinic & Patient Management Platform  |  ASP.NET Core 8 + SQL Server', new_x='LMARGIN', new_y='NEXT', align='C')
            self.ln(3)

    def footer(self):
        self.set_y(-12)
        self.set_font('Helvetica', '', 7)
        self.set_text_color(100, 116, 139)
        self.cell(0, 6, f'Page {self.page_no()}  |  MediCare Database Schema  |  December 2026', new_x='LMARGIN', new_y='NEXT', align='C')

    def title_page(self):
        self.add_page()
        self.set_fill_color(15, 23, 42)
        self.rect(0, 0, self.W, self.H, 'F')
        self.set_fill_color(184, 134, 11)
        self.rect(0, self.H - 10, self.W, 10, 'F')
        
        self.set_y(70)
        self.set_font('Helvetica', 'B', 30)
        self.set_text_color(255, 255, 255)
        self.cell(0, 18, 'MediCare', new_x='LMARGIN', new_y='NEXT', align='C')
        
        self.set_font('Helvetica', 'B', 20)
        self.set_text_color(184, 134, 11)
        self.cell(0, 14, 'Entity Relationship Diagram (ERD)', new_x='LMARGIN', new_y='NEXT', align='C')
        
        self.ln(8)
        self.set_font('Helvetica', '', 13)
        self.set_text_color(200, 210, 220)
        self.cell(0, 8, 'Integrated Clinic & Patient Management Platform', new_x='LMARGIN', new_y='NEXT', align='C')
        self.cell(0, 8, 'Complete Database Schema - All Tables, Keys & Relationships', new_x='LMARGIN', new_y='NEXT', align='C')
        
        self.ln(25)
        self.set_font('Helvetica', '', 10)
        info = [
            'Backend:  ASP.NET Core 8 Web API',
            'Database:  SQL Server (Entity Framework Core)',
            'Authentication:  ASP.NET Core Identity (Guid)',
            'Total Tables:  21',
            'Date:  December 2026',
        ]
        for item in info:
            self.cell(0, 7, item, new_x='LMARGIN', new_y='NEXT', align='C')
        
        self.ln(30)
        self.set_font('Helvetica', 'I', 9)
        self.set_text_color(150, 160, 170)
        self.cell(0, 6, 'Confidential - Internal Review & Handoff', new_x='LMARGIN', new_y='NEXT', align='C')

    def legend_page(self):
        self.add_page()
        self.set_font('Helvetica', 'B', 20)
        self.set_text_color(15, 23, 42)
        self.cell(0, 12, 'Legend & Key Notation', new_x='LMARGIN', new_y='NEXT')
        self.ln(5)
        
        items = [
            ('PK', 'Primary Key', (184, 134, 11)),
            ('FK', 'Foreign Key', (197, 160, 89)),
            ('1:M', 'One-to-Many relationship', (15, 23, 42)),
            ('1:1', 'One-to-One relationship', (15, 23, 42)),
            ('Self', 'Self-referencing relationship', (15, 23, 42)),
            ('?', 'Nullable column', (100, 116, 139)),
        ]
        
        self.set_font('Helvetica', '', 11)
        self.set_text_color(60, 70, 80)
        for code, desc, color in items:
            self.set_fill_color(*color)
            self.rect(self.get_x(), self.get_y() + 1, 6, 6, 'F')
            self.set_text_color(0, 0, 0)
            self.cell(8, 8, '', new_x='RIGHT', new_y='TOP')
            self.set_text_color(*color)
            self.set_font('Helvetica', 'B', 11)
            self.cell(12, 8, code, new_x='RIGHT', new_y='TOP')
            self.set_text_color(60, 70, 80)
            self.set_font('Helvetica', '', 11)
            self.cell(0, 8, desc, new_x='LMARGIN', new_y='NEXT')
        
        self.ln(15)
        
        self.set_font('Helvetica', 'B', 14)
        self.set_text_color(15, 23, 42)
        self.cell(0, 10, 'Database Tables (21)', new_x='LMARGIN', new_y='NEXT')
        self.ln(3)
        
        tables = [
            '1.  AspNetUsers          - Users (Identity: Patients, Doctors, Admin)',
            '2.  AspNetRoles          - Roles (Patient, Doctor, Admin)',
            '3.  AspNetUserRoles    - User-to-Role mapping',
            '4.  DoctorProfile        - Doctor profile details',
            '5.  PatientProfile       - Patient profile details',
            '6.  Specialization       - Medical specializations',
            '7.  DoctorSpecialization - Doctor x Specialization (M:N)',
            '8.  DoctorAvailability   - Doctor weekly schedule',
            '9.  DoctorTimeOff        - Doctor time off / leave',
            '10. Appointment        - Appointments / bookings',
            '11. MedicalRecord      - Patient medical records',
            '12. MedicalRecordRevision - Record revision history',
            '13. Prescription       - Medical prescriptions',
            '14. PrescriptionItem   - Prescription medications',
            '15. MedicalDocument    - Uploaded medical documents',
            '16. DoctorCertificate  - Doctor certificates (Admin approval)',
            '17. Notification       - System notifications',
            '18. NotificationPreference - User notification settings',
            '19. ClinicSetting      - Clinic configuration',
            '20. AuditLog           - Security audit trail',
            '21. PatientAllergy     - Patient allergies',
        ]
        
        self.set_font('Helvetica', '', 10)
        self.set_text_color(60, 70, 80)
        for t in tables:
            self.cell(0, 6, t, new_x='LMARGIN', new_y='NEXT')

    def add_table(self, title, columns, relationships):
        """Add a table with its columns and relationships.
        columns: list of (key_flag, name, type) tuples
        """
        # Check if we need a new page
        if self.get_y() > self.H - 50:
            self.add_page()
        
        # Table header bar
        self.set_fill_color(15, 23, 42)
        self.rect(15, self.get_y(), self.W - 30, 8, 'F')
        self.set_xy(17, self.get_y() + 1)
        self.set_font('Helvetica', 'B', 11)
        self.set_text_color(255, 255, 255)
        self.cell(0, 6, title, new_x='LMARGIN', new_y='NEXT')
        self.ln(1)
        
        # Column headers
        self.set_fill_color(240, 244, 248)
        self.set_draw_color(200, 210, 220)
        self.set_line_width(0.3)
        self.rect(15, self.get_y(), self.W - 30, 6, 'DF')
        self.set_xy(17, self.get_y() + 0.5)
        self.set_font('Helvetica', 'B', 7.5)
        self.set_text_color(15, 23, 42)
        self.cell(12, 5, 'Key', new_x='RIGHT', new_y='TOP', align='C')
        self.cell(55, 5, 'Column Name', new_x='RIGHT', new_y='TOP', align='C')
        self.cell(40, 5, 'Data Type', new_x='LMARGIN', new_y='NEXT', align='C')
        
        # Column rows
        self.set_font('Helvetica', '', 8)
        for key_flag, name, type_val in columns:
            # Check if we need new page mid-table
            if self.get_y() > self.H - 30:
                self.add_page()
                # Re-draw header
                self.set_fill_color(15, 23, 42)
                self.rect(15, self.get_y(), self.W - 30, 8, 'F')
                self.set_xy(17, self.get_y() + 1)
                self.set_font('Helvetica', 'B', 11)
                self.set_text_color(255, 255, 255)
                self.cell(0, 6, f'{title} (continued)', new_x='LMARGIN', new_y='NEXT')
                self.ln(1)
                self.set_fill_color(240, 244, 248)
                self.rect(15, self.get_y(), self.W - 30, 6, 'DF')
                self.set_xy(17, self.get_y() + 0.5)
                self.set_font('Helvetica', 'B', 7.5)
                self.set_text_color(15, 23, 42)
                self.cell(12, 5, 'Key', new_x='RIGHT', new_y='TOP', align='C')
                self.cell(55, 5, 'Column Name', new_x='RIGHT', new_y='TOP', align='C')
                self.cell(40, 5, 'Data Type', new_x='LMARGIN', new_y='NEXT', align='C')
            
            self.set_draw_color(200, 210, 220)
            self.set_line_width(0.3)
            self.rect(15, self.get_y(), self.W - 30, 6, 'D')
            
            self.set_xy(17, self.get_y() + 0.5)
            if key_flag == 'PK':
                self.set_text_color(184, 134, 11)
                self.set_font('Helvetica', 'B', 8)
                self.cell(12, 5, 'PK', new_x='RIGHT', new_y='TOP', align='C')
            elif key_flag == 'FK':
                self.set_text_color(197, 160, 89)
                self.set_font('Helvetica', 'B', 8)
                self.cell(12, 5, 'FK', new_x='RIGHT', new_y='TOP', align='C')
            elif key_flag == 'PK,FK':
                self.set_text_color(184, 134, 11)
                self.set_font('Helvetica', 'B', 8)
                self.cell(12, 5, 'PK,FK', new_x='RIGHT', new_y='TOP', align='C')
            elif key_flag == 'PK1,FK':
                self.set_text_color(184, 134, 11)
                self.set_font('Helvetica', 'B', 8)
                self.cell(12, 5, 'PK1,FK', new_x='RIGHT', new_y='TOP', align='C')
            elif key_flag == 'PK2,FK':
                self.set_text_color(184, 134, 11)
                self.set_font('Helvetica', 'B', 8)
                self.cell(12, 5, 'PK2,FK', new_x='RIGHT', new_y='TOP', align='C')
            else:
                self.set_text_color(100, 116, 139)
                self.set_font('Helvetica', '', 8)
                self.cell(12, 5, '', new_x='RIGHT', new_y='TOP', align='C')
            
            self.set_text_color(30, 40, 50)
            self.set_font('Helvetica', '', 8)
            self.cell(55, 5, name, new_x='RIGHT', new_y='TOP', align='C')
            
            self.cell(40, 5, type_val, new_x='LMARGIN', new_y='NEXT', align='C')
        
        self.ln(3)
        
        # Relationships
        if relationships:
            self.set_font('Helvetica', 'B', 9)
            self.set_text_color(15, 23, 42)
            self.cell(0, 6, 'Relationships:', new_x='LMARGIN', new_y='NEXT')
            self.set_font('Helvetica', '', 8)
            self.set_text_color(60, 70, 80)
            for rel in relationships:
                if self.get_y() > self.H - 25:
                    self.add_page()
                self.cell(5, 5, '', new_x='RIGHT', new_y='TOP')
                self.cell(0, 5, '- ' + rel, new_x='LMARGIN', new_y='NEXT')
        
        self.ln(8)

    def generate(self):
        self.title_page()
        self.legend_page()
        
        # Each column: (key_flag, name, type)
        tables = [
            {
                'title': 'AspNetUsers',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('', 'UserName', 'string'),
                    ('', 'NormalizedUserName', 'string'),
                    ('', 'Email', 'string'),
                    ('', 'NormalizedEmail', 'string'),
                    ('', 'EmailConfirmed', 'bool'),
                    ('', 'PasswordHash', 'string'),
                    ('', 'FullName', 'string'),
                    ('', 'IsActive', 'bool'),
                    ('', 'CreatedAtUtc', 'DateTime'),
                    ('FK', 'DoctorProfile', 'Guid (1:1)'),
                    ('FK', 'PatientProfile', 'Guid (1:1)'),
                ],
                'relationships': [
                    '1:1 DoctorProfile (UserId)',
                    '1:1 PatientProfile (UserId)',
                    '1:M Notifications (UserId)',
                    '1:M MedicalRecordRevisions (EditedByUserId)',
                    '1:M MedicalDocuments (UploadedByUserId)',
                    '1:M DoctorCertificates (ReviewedByUserId)',
                    '1:M AuditLogs (ActorUserId)',
                    '1:1 NotificationPreference (UserId)',
                ]
            },
            {
                'title': 'DoctorProfile',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'UserId', 'Guid'),
                    ('', 'LicenseNumber', 'string'),
                    ('', 'Bio', 'string'),
                    ('', 'City', 'string'),
                    ('', 'ConsultationFee', 'decimal'),
                    ('', 'SlotMinutes', 'short'),
                    ('', 'ApprovalStatus', 'enum'),
                    ('', 'IsListed', 'bool'),
                ],
                'relationships': [
                    'M:1 ApplicationUser (UserId)',
                    '1:M Appointments (DoctorProfileId)',
                    '1:M DoctorCertificates (DoctorProfileId)',
                    '1:M DoctorAvailabilities (DoctorProfileId)',
                    '1:M DoctorTimeOffs (DoctorProfileId)',
                    '1:M MedicalRecords (DoctorProfileId)',
                    'M:N Specialization (via DoctorSpecialization)',
                ]
            },
            {
                'title': 'PatientProfile',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'UserId', 'Guid'),
                    ('', 'DateOfBirth', 'DateOnly?'),
                    ('', 'Gender', 'string?'),
                    ('', 'Address', 'string?'),
                    ('', 'AllergySummary', 'string?'),
                    ('', 'MedicalHistorySummary', 'string?'),
                    ('', 'EmergencyContact', 'string?'),
                ],
                'relationships': [
                    'M:1 ApplicationUser (UserId)',
                    '1:M Appointments (PatientProfileId)',
                    '1:M MedicalDocuments (PatientProfileId)',
                    '1:M PatientAllergies (PatientProfileId)',
                    '1:M MedicalRecords (PatientProfileId)',
                ]
            },
            {
                'title': 'Specialization',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('', 'Name', 'string'),
                    ('', 'Description', 'string'),
                    ('', 'IsActive', 'bool'),
                ],
                'relationships': [
                    '1:M DoctorSpecializations (SpecializationId)',
                ]
            },
            {
                'title': 'DoctorSpecialization',
                'columns': [
                    ('PK1,FK', 'DoctorProfileId', 'Guid'),
                    ('PK2,FK', 'SpecializationId', 'Guid'),
                ],
                'relationships': [
                    'M:1 DoctorProfile (DoctorProfileId)',
                    'M:1 Specialization (SpecializationId)',
                ]
            },
            {
                'title': 'DoctorAvailability',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'DoctorProfileId', 'Guid'),
                    ('', 'DayOfWeek', 'enum'),
                    ('', 'StartTime', 'TimeOnly'),
                    ('', 'EndTime', 'TimeOnly'),
                    ('', 'BreakStart', 'TimeOnly?'),
                    ('', 'BreakEnd', 'TimeOnly?'),
                    ('', 'IsActive', 'bool'),
                ],
                'relationships': [
                    'M:1 DoctorProfile (DoctorProfileId)',
                ]
            },
            {
                'title': 'DoctorTimeOff',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'DoctorProfileId', 'Guid'),
                    ('', 'StartUtc', 'DateTime'),
                    ('', 'EndUtc', 'DateTime'),
                    ('', 'Reason', 'string?'),
                ],
                'relationships': [
                    'M:1 DoctorProfile (DoctorProfileId)',
                ]
            },
            {
                'title': 'Appointment',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'DoctorProfileId', 'Guid'),
                    ('FK', 'PatientProfileId', 'Guid'),
                    ('', 'StartUtc', 'DateTime'),
                    ('', 'EndUtc', 'DateTime'),
                    ('', 'Status', 'enum'),
                    ('', 'Reason', 'string?'),
                    ('', 'DecisionReason', 'string?'),
                    ('', 'FeeSnapshot', 'decimal'),
                    ('FK', 'PreviousAppointment', 'Guid? (self)'),
                    ('', 'CreatedAtUtc', 'DateTime'),
                ],
                'relationships': [
                    'M:1 DoctorProfile (DoctorProfileId)',
                    'M:1 PatientProfile (PatientProfileId)',
                    'Self Appointment (PreviousAppointmentId)',
                    '1:1 MedicalRecord (AppointmentId)',
                    '1:M Notifications (AppointmentId)',
                ]
            },
            {
                'title': 'MedicalRecord',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'AppointmentId', 'Guid'),
                    ('FK', 'PatientProfileId', 'Guid'),
                    ('FK', 'DoctorProfileId', 'Guid'),
                    ('', 'Symptoms', 'string'),
                    ('', 'Diagnosis', 'string'),
                    ('', 'TreatmentNotes', 'string'),
                    ('', 'CurrentRevision', 'int'),
                    ('', 'CreatedAtUtc', 'DateTime'),
                    ('', 'UpdatedAtUtc', 'DateTime?'),
                ],
                'relationships': [
                    'M:1 Appointment (AppointmentId)',
                    'M:1 PatientProfile (PatientProfileId)',
                    'M:1 DoctorProfile (DoctorProfileId)',
                    '1:M MedicalRecordRevisions (MedicalRecordId)',
                    '1:M Prescriptions (MedicalRecordId)',
                    '1:M MedicalDocuments (MedicalRecordId)',
                ]
            },
            {
                'title': 'MedicalRecordRevision',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'MedicalRecordId', 'Guid'),
                    ('FK', 'EditedByUserId', 'Guid'),
                    ('', 'RevisionNumber', 'int'),
                    ('', 'Symptoms', 'string'),
                    ('', 'Diagnosis', 'string'),
                    ('', 'TreatmentNotes', 'string'),
                    ('', 'EditedAtUtc', 'DateTime'),
                ],
                'relationships': [
                    'M:1 MedicalRecord (MedicalRecordId)',
                    'M:1 ApplicationUser (EditedByUserId)',
                ]
            },
            {
                'title': 'Prescription',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'MedicalRecordId', 'Guid'),
                    ('FK', 'CreatedByDoctorId', 'Guid'),
                    ('FK', 'SupersedesPrescription', 'Guid? (self)'),
                    ('', 'Version', 'int'),
                    ('', 'Status', 'enum'),
                    ('', 'Instructions', 'string?'),
                    ('', 'CancellationReason', 'string?'),
                    ('', 'CreatedAtUtc', 'DateTime'),
                ],
                'relationships': [
                    'M:1 MedicalRecord (MedicalRecordId)',
                    'M:1 DoctorProfile (CreatedByDoctorId)',
                    'Self Prescription (SupersedesPrescriptionId)',
                    '1:M PrescriptionItems (PrescriptionId)',
                ]
            },
            {
                'title': 'PrescriptionItem',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'PrescriptionId', 'Guid'),
                    ('', 'MedicationName', 'string'),
                    ('', 'Dosage', 'string'),
                    ('', 'Frequency', 'string'),
                    ('', 'DurationDays', 'short'),
                    ('', 'Instructions', 'string?'),
                ],
                'relationships': [
                    'M:1 Prescription (PrescriptionId)',
                ]
            },
            {
                'title': 'MedicalDocument',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'PatientProfileId', 'Guid'),
                    ('FK', 'MedicalRecordId?', 'Guid?'),
                    ('FK', 'UploadedByUserId', 'Guid'),
                    ('', 'StorageKey', 'string'),
                    ('', 'OriginalFileName', 'string'),
                    ('', 'ContentType', 'string'),
                    ('', 'SizeBytes', 'long'),
                    ('', 'Sha256', 'string'),
                    ('', 'UploadedAtUtc', 'DateTime'),
                    ('', 'IsDeleted', 'bool'),
                ],
                'relationships': [
                    'M:1 PatientProfile (PatientProfileId)',
                    'M:1 MedicalRecord? (MedicalRecordId)',
                    'M:1 ApplicationUser (UploadedByUserId)',
                ]
            },
            {
                'title': 'DoctorCertificate',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'DoctorProfileId', 'Guid'),
                    ('', 'CertificateType', 'enum'),
                    ('', 'ReviewStatus', 'enum'),
                    ('', 'ReviewNotes', 'string?'),
                    ('FK', 'ReviewedByUser?', 'Guid?'),
                    ('', 'StorageKey', 'string'),
                    ('', 'OriginalFileName', 'string'),
                    ('', 'ContentType', 'string'),
                    ('', 'SizeBytes', 'long'),
                    ('', 'Sha256', 'string'),
                    ('', 'UploadedAtUtc', 'DateTime'),
                    ('', 'IsDeleted', 'bool'),
                ],
                'relationships': [
                    'M:1 DoctorProfile (DoctorProfileId)',
                    'M:1 ApplicationUser? (ReviewedByUserId)',
                ]
            },
            {
                'title': 'Notification',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'UserId', 'Guid'),
                    ('FK', 'AppointmentId?', 'Guid?'),
                    ('', 'Channel', 'enum'),
                    ('', 'Status', 'enum'),
                    ('', 'Type', 'string'),
                    ('', 'Payload', 'string'),
                    ('', 'CreatedAtUtc', 'DateTime'),
                    ('', 'SentAtUtc', 'DateTime?'),
                    ('', 'ReadAtUtc', 'DateTime?'),
                ],
                'relationships': [
                    'M:1 ApplicationUser (UserId)',
                    'M:1 Appointment? (AppointmentId)',
                ]
            },
            {
                'title': 'NotificationPreference',
                'columns': [
                    ('PK,FK', 'UserId', 'Guid'),
                    ('', 'EmailEnabled', 'bool'),
                    ('', 'SmsEnabled', 'bool'),
                    ('', 'InAppEnabled', 'bool'),
                    ('', 'SmsConsentAtUtc', 'DateTime?'),
                ],
                'relationships': [
                    '1:1 ApplicationUser (UserId)',
                ]
            },
            {
                'title': 'PatientAllergy',
                'columns': [
                    ('PK', 'Id', 'Guid'),
                    ('FK', 'PatientProfileId', 'Guid'),
                    ('', 'Allergen', 'string'),
                    ('', 'Reaction', 'string?'),
                    ('', 'Notes', 'string?'),
                    ('', 'IsActive', 'bool'),
                    ('', 'RecordedAtUtc', 'DateTime'),
                    ('', 'ConfirmedAtUtc', 'DateTime?'),
                ],
                'relationships': [
                    'M:1 PatientProfile (PatientProfileId)',
                ]
            },
            {
                'title': 'ClinicSetting',
                'columns': [
                    ('PK', 'Key', 'string'),
                    ('', 'Value', 'string'),
                    ('', 'UpdatedAtUtc', 'DateTime'),
                ],
                'relationships': [],
            },
            {
                'title': 'AuditLog',
                'columns': [
                    ('PK', 'Id', 'long'),
                    ('FK', 'ActorUserId', 'Guid'),
                    ('', 'Action', 'string'),
                    ('', 'EntityType', 'string'),
                    ('', 'EntityId', 'string'),
                    ('FK', 'PatientProfileId?', 'Guid?'),
                    ('', 'OccurredAtUtc', 'DateTime'),
                    ('', 'IpAddress', 'string?'),
                    ('', 'Details', 'string?'),
                ],
                'relationships': [
                    'M:1 ApplicationUser (ActorUserId)',
                    'M:1 PatientProfile? (PatientProfileId)',
                ]
            },
        ]
        
        for table in tables:
            self.add_table(table['title'], table['columns'], table['relationships'])
        
        output_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'MediCare_ERD.pdf')
        self.output(output_path)
        print(f'PDF saved to: {output_path}')


if __name__ == '__main__':
    pdf = ERDPDF()
    pdf.generate()