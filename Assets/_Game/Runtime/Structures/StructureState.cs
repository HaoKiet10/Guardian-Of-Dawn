namespace GuardianOfDawn
{
    public enum StructureState
    {
        Active,
        Rubble,
        // Hit by light while protected by Giáp phản quang (R14): stops working until the night and keeps its tier
        // (GDD 4.4). A second hit the same day destroys it.
        Overheated
    }
}
