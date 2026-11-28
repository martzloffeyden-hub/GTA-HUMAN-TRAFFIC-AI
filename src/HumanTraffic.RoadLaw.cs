// Human Traffic AI V5 - "Road Law": real speed limits, impaired and distracted drivers,
// yielding to sirens and police traffic stops. Pure rules, no GTA references (unit tested).
using System;

namespace HumanTrafficAI
{
  public enum RoadKind { Street, Avenue, Rural, Highway, Freeway }

  public static class RoadLawPolicy
  {
    // Road type from the street name San Andreas uses (Del Perro Fwy, Great Ocean Hwy, Vespucci Blvd...).
    public static RoadKind Classify(string street)
    {
      if(string.IsNullOrEmpty(street))return RoadKind.Street;
      string s=" "+street.ToLowerInvariant()+" ";
      if(s.Contains(" fwy ")||s.Contains("freeway"))return RoadKind.Freeway;
      if(s.Contains(" hwy ")||s.Contains("highway")||s.Contains(" route ")||s.Contains("interstate"))return RoadKind.Highway;
      if(s.Contains(" blvd ")||s.Contains("boulevard")||s.Contains(" ave ")||s.Contains("avenue")||s.Contains(" pkwy ")||s.Contains("parkway"))return RoadKind.Avenue;
      if(s.Contains(" rd ")||s.Contains(" road ")||s.Contains(" trail "))return RoadKind.Rural;
      return RoadKind.Street;
    }

    // US posted limits: 65 / 55 / 45 / 40 / 30 mph.
    public static int LimitKmh(RoadKind k)
    {
      switch(k)
      {
        case RoadKind.Freeway: return 105;
        case RoadKind.Highway: return 89;
        case RoadKind.Rural: return 72;
        case RoadKind.Avenue: return 64;
        default: return 48;
      }
    }

    // Most drivers go a little over; aggressive ones a lot, law-abiding ones under.
    public static float PersonalOverspeed(int aggression,int law)
    {
      float v=.04f+(aggression-law)/300f;
      return v<-.12f?-.12f:(v>.30f?.30f:v);
    }

    public static float TargetKmh(int limit,float personal,float rain,bool fog,bool night,bool rush,bool drunk)
    {
      float v=limit*(1f+personal);
      if(rain>.2f)v*=1f-.18f*Math.Min(1f,rain);
      if(fog)v*=.75f;
      if(night)v*=1.03f;
      if(rush)v*=.75f;
      if(drunk)v*=1.2f;
      return v<10f?10f:(v>200f?200f:v);
    }

    public static bool RushHour(int hour){return (hour>=7&&hour<10)||(hour>=16&&hour<19);}

    // About 6 % of drivers out between 22:00 and 04:00 are impaired; almost none by day.
    public static bool Drunk(int hour,double roll){return (hour>=22||hour<4)?roll<.06:roll<.005;}
    public static bool Distracted(double roll){return roll<.08;}

    // Slow drunk weave plus a faster correction wobble (steer bias).
    public static float Weave(float t,float seed)
    {
      return .14f*(float)Math.Sin(t*.9+seed)+.05f*(float)Math.Sin(t*2.3+seed*1.7);
    }

    public static bool Speeding(float kmh,int limit){return kmh>limit*1.15f+5f;}

    // A car ahead of an emergency vehicle, in its path, within 70 m.
    public static bool InPathOf(float relX,float relY,float fwdX,float fwdY)
    {
      float along=relX*fwdX+relY*fwdY;
      float lateral=Math.Abs(relX*fwdY-relY*fwdX);
      return along>0f&&along<70f&&lateral<12f;
    }

    public static int FineDollars(float overKmh)
    {
      return overKmh<15f?150:overKmh<30f?250:overKmh<45f?450:800;
    }
  }
}
