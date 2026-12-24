using System;

namespace CUCoreLib.Helpers
{
    public static class CUCoreUtils
    {
        public static Body Local;
        public static bool TryGetBody(out Body b)
        {
            b = Local;
            return b != null;
        }

        public static event Action<Body,Item> OnEatPlayer;
        public static void Signal(Body b,Item i){if(OnEatPlayer!=null)OnEatPlayer(b,i);}
        public static void Meal(Item i)
        {
            Signal(Local,i);
        }
    }
}
