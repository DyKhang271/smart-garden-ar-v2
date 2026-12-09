namespace SmartGarden.Core
{
    // Presentation selection survives Main -> AR -> Main; app/store lifetime stays in Bootstrap.
    public static class NavigationState
    {
        public static string MainPage = "Garden";
        public static string SelectedPlantId = "plant-01";
        internal static bool ReturningFromAr;
    }
}
