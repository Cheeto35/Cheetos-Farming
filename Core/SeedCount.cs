namespace CheetosFarming
{
    // Planting: a seed pouch, or the game's pouch holding a stack of them, held down at a plot's soil plants one seed.
    public static class SeedCount
    {
        // Is a pouch (its bottom at pouchY) down at the soil (top at soilY)? Up to 0.3 m above, or a little into it.
        public static bool Dipped(float pouchY, float soilY) { float d = pouchY - soilY; return d >= -0.15f && d <= 0.3f; }
    }
}
