namespace FmSave;

// Only the common read model is shared. SaveAs and live edits have different commit semantics.
public interface IPersonSource
{
    string Club { get; }
    DateOnly? GameDate { get; }
    IReadOnlyList<Person> People { get; }
    int Value(Person p, Field field);
    int Original(Person p, Field field);
    int Current(Person p);
    int Potential(Person p);
    string Position(Person p);
    int? Age(Person p);
    DateOnly? ContractDate(Person p, bool expiry);
}
