namespace Shared;

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

public class Event
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Venue { get; set; } = "";
    public decimal Price { get; set; }
    public int AvailablePlaces { get; set; }
}

public class Seat
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string Row { get; set; } = "";
    public string Status { get; set; } = "Free";
}

public class Ticket
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public int SeatId { get; set; }
    public int CustomerId { get; set; }
    public string Status { get; set; } = "Reserved";
}
