using UnityEngine;

public class Body : MonoBehaviour
{
    public Talker talker; public int overdoseIndex;
    public void HandleBodyTemperature(Painkillers p){}public void HandleRadiationSickness(){}
    public void Eat(float food,float fat,int category){} public void DoGoreSound(){} public float bloodVolume = 100;
    public bool alive { get; set; }

    public Limb[] limbs = new Limb[]
    {
        new Limb()
    };
}

public class PlayerCamera : MonoBehaviour
{
    public static PlayerCamera main;
    public Body body;
    public bool didDeathScreen; public int caloriesConsumed;
}

public class WorldGeneration : MonoBehaviour
{
    public static WorldGeneration world;
    public int biomeDepth;
    public static float TotalRunTime()
    {
        return Time.unscaledTime;
    }
}

public class Item : MonoBehaviour
{
    public float condition=1;public void GeofruitFixtureUse(Body actor,Item actual){}
    public string id; public ItemInfo Stats {get;set;}=new ItemInfo();
    public string fullName { get; set; }
}

public class Limb : MonoBehaviour
{
    public float muscleHealth=100,skinHealth=100,bleedAmount,pain;
    public bool broken,dislocated;public Body body;
}

public class BuildingEntity : MonoBehaviour
{
    public bool indestructible;
    public bool didDestroyRoutine;
    public string id;
    public void CheckDamage()
    {
        didDestroyRoutine = true;
    }
}

public class ItemInfo{public string category="food";}
public class LiquidStack{public string liquidId;}
public class WaterContainerItem : MonoBehaviour {
    public System.Collections.Generic.List<LiquidStack> stack=new System.Collections.Generic.List<LiquidStack>();
    public float CurrentTotal {get;set;} public void Drink(Body b,float n,string snd){}
}
public class SpiderHandler {public virtual void DamageLimb(Limb l){}}
public class SpiderHandlerTBE:SpiderHandler {public override void DamageLimb(Limb l){}}

public class TraderScript{public Body body{get;set;}public void TryHaggle(){}}
public class LiquidType{public bool localeFromItem;public string localeName;}
public enum Painkillers{None}
public static class Liquids{public static void LowGradeStimulantStep(Limb limb){}public static System.Collections.Generic.Dictionary<string,LiquidType> Registry=new System.Collections.Generic.Dictionary<string,LiquidType>();}
public static class Locale{public static string GetItem(string id){return "ITEM:"+id;}public static string GetOther(string key){return "LOCALE:"+key;}}

public class MockCaption{public string text{get;set;}="" ;}
public class Talker:MonoBehaviour{public Body body;public MockCaption text=new MockCaption();public string currentString;public float timeSinceTalked;public void Update(){}public void Talk(System.Collections.Generic.List<string> s,Limb l,bool a,bool b){}}
