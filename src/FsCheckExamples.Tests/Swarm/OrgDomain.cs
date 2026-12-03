namespace FsCheckExamples.Tests.Swarm;

// Sample hierarchy used by the scoped generator tests.
public enum Role { Engineer, Manager, Intern }
public record Employee(string Name, int Age, bool Active, Role Role);
public record Team(string Name, List<Employee> Members);
public record Department(string Name, List<Team> Teams);
public record Company(string Name, List<Department> Departments);
