namespace TicketRush.Domain;

public class ConflictException : DomainException
{
    public ConflictException(string message) : base(message)
    {
    }
}
