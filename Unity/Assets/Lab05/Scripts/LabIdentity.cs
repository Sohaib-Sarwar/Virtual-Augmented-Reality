using UnityEngine;

namespace Lab05
{
    /// <summary>
    /// Stamps the submission with the student's name.
    ///
    /// It writes a banner to the Unity Console the moment Play Mode starts, which is
    /// what the recorded demo shows, and exposes the same strings to
    /// <see cref="LocomotionHUD"/> so the name is burnt into the Game view for the
    /// whole 30-second video rather than only in a console line that scrolls away.
    ///
    /// Kept as its own component so the identity lives in one place instead of being
    /// scattered through the HUD and the builders.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Lab 05/Lab Identity")]
    public sealed class LabIdentity : MonoBehaviour
    {
        [Header("Student")]
        [SerializeField] private string studentName = "Sohaib Sarwar";

        [Tooltip("Shown under the greeting and in the Console banner.")]
        [SerializeField] private string registrationNumber = "465597";

        [Header("Course")]
        [SerializeField] private string courseCode = "CS-365";
        [SerializeField] private string courseTitle = "Virtual and Augmented Reality";
        [SerializeField] private string labTitle = "Lab 05 — Locomotion in VR";

        /// <summary>"Hi, this is Sohaib Sarwar" — the line shown on screen and logged.</summary>
        public string Greeting => $"Hi, this is {studentName}";

        public string StudentName => studentName;
        public string RegistrationNumber => registrationNumber;
        public string LabTitle => labTitle;

        /// <summary>"CS-365 · Virtual and Augmented Reality" for the HUD subtitle.</summary>
        public string CourseLine => $"{courseCode} · {courseTitle}";

        /// <summary>Name plus registration number when one has been filled in.</summary>
        public string Signature => string.IsNullOrWhiteSpace(registrationNumber)
            ? studentName
            : $"{studentName}  ({registrationNumber})";

        private void Start()
        {
            // A single multi-line entry rather than several: the Console collapses
            // repeats, and one block is easier to read in a screen recording.
            Debug.Log(
                $"==================================================\n" +
                $"   {Greeting}\n" +
                $"   {labTitle}\n" +
                $"   {CourseLine}\n" +
                (string.IsNullOrWhiteSpace(registrationNumber)
                    ? string.Empty
                    : $"   Registration: {registrationNumber}\n") +
                $"==================================================");
        }

        /// <summary>Lets the scene builder set these without touching private fields.</summary>
        public void Configure(string student, string registration)
        {
            studentName = student;
            registrationNumber = registration;
        }
    }
}
