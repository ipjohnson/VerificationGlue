namespace FluentAssertionsComparison.Cases;

public record Order(int Id, string State);

public record RushOrder(int Id, string State) : Order(Id, State);

public record struct Point(int X, int Y);
