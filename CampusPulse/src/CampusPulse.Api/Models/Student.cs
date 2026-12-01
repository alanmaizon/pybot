namespace CampusPulse.Api.Models;

public sealed class Student
{
    private Student()
    {
    }

    public Student(string studentNumber, string firstName, string lastName)
    {
        Id = Guid.NewGuid();
        StudentNumber = studentNumber.Trim();
        StudentNumberKey = StudentNumber.ToUpperInvariant();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
    }

    public Guid Id { get; private set; }
    public string StudentNumber { get; private set; } = string.Empty;
    public string StudentNumberKey { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public ICollection<Enrollment> Enrollments { get; private set; } = new List<Enrollment>();
}
