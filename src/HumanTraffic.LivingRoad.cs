// Human Traffic AI V4 - pure traffic flow, variety, adaptive load and social responses.
// Standalone decision helpers: no game or native dependencies.
using System;
namespace HumanTrafficAI
{
  public enum CourtesyReply { None, Indicator, Horn, HornAndIndicator }
  public static class LivingRoadPolicy
  {
    public static float Clamp(float value,float low,float high)
    {
      return Math.Max(low,Math.Min(high,value));
    }
    public static int Clamp(int value,int low,int high)
    {
      return Math.Max(low,Math.Min(high,value));
    }
    public static float ContextSpeed(DriverProfile p,TrafficSignals s,
      TrafficMode mode,float wanted)
    {
      if(p==null || s==null)return Clamp(wanted,3f,35f);
      float result=wanted;
      if(s.Siren)result=Math.Min(result,9f);
      if(s.NearCrash)result=Math.Min(result,5f);
      if(s.AtTrafficSignal && s.CurrentSpeed<3f)result=Math.Min(result,4.3f);
      if(s.DistanceAhead<6f)result=Math.Min(result,3.0f);
      else if(s.DistanceAhead<10f)result=Math.Min(result,5f);
      else if(s.DistanceAhead<16f)result=Math.Min(result,9f);
      else if(s.DistanceAhead<25f)result=Math.Min(result,14f);
      if(s.Jam)result=Math.Min(result,8f);
      if(s.Rain)result*=0.83f;
      if(s.Night && p.Focus<60)result*=0.9f;
      if(p.Family==5 || p.Family==6)result=Math.Min(result,24f);
      float max=mode==TrafficMode.Chaos?34f:
                 mode==TrafficMode.Balanced?29f:25f;
      return Clamp(result,2.8f,max);
    }
    public static float SmoothTarget(float previous,float wanted,float maxStep)
    {
      if(previous<=0f)return wanted;
      return Clamp(wanted,previous-maxStep,previous+maxStep);
    }
    public static bool AllowHorn(DriverProfile p,TrafficSignals s,
      TrafficMode mode,int sinceLastMs)
    {
      if(p==null || s==null)return false;
      if(s.Siren)return false;
      if(s.AtTrafficSignal && !s.Blocked && !s.OtherHonk && !s.PlayerHonk)
        return false;
      if((p.Family==5 || p.Family==6) && !s.Blocked &&
         !s.PlayerHonk && !s.OtherHonk)return false;
      int gap=mode==TrafficMode.Realistic?7200:
              mode==TrafficMode.Balanced?4200:2700;
      if(p.Patience>=83)gap+=1800;
      if(s.NearCrash)gap=Math.Min(gap,2800);
      return sinceLastMs>=gap;
    }
    public static int DecisionBudget(int live,int configured)
    {
      configured=Clamp(configured,1,6);
      if(live<1)return 0;
      if(live<=4)return Math.Min(configured,1);
      if(live<=11)return Math.Min(configured,2);
      if(live<=21)return Math.Min(configured,3);
      return configured;
    }
    public static int FpsBudget(int activeBudget,float fps)
    {
      if(activeBudget<=0)return 0;
      if(float.IsNaN(fps)||float.IsInfinity(fps)||fps<=0f)return activeBudget;
      if(fps<22f)return Math.Min(activeBudget,1);
      if(fps<32f)return Math.Min(activeBudget,2);
      if(fps<42f)return Math.Min(activeBudget,3);
      return activeBudget;
    }
    public static int FpsScanDelay(int scheduledMs,float fps)
    {
      if(float.IsNaN(fps)||float.IsInfinity(fps)||fps<=0f)return scheduledMs;
      if(fps<24f)return Math.Max(scheduledMs,2800);
      if(fps<34f)return Math.Max(scheduledMs,1900);
      return scheduledMs;
    }
    public static int ScanDelay(int configured,int live)
    {
      configured=Clamp(configured,700,6000);
      if(live==0)return Math.Max(700,(int)(configured*0.75f));
      if(live>42)return Math.Min(6000,(int)(configured*1.25f));
      return configured;
    }
    public static int SceneDelay(TrafficMode mode,int active)
    {
      int baseMs=AutonomousTrafficPolicy.IntervalMs(mode);
      if(active<=1)return baseMs*3;
      if(active<=4)return baseMs*2;
      return baseMs;
    }
    public static AutonomousScene VariedScene(AutonomousScene proposal,
      AutonomousScene previous,int consecutive,DriverProfile p,TrafficSignals s)
    {
      if(proposal==AutonomousScene.None || p==null || s==null)return proposal;
      if(consecutive<1 || proposal!=previous)return proposal;
      if(s.AtTrafficSignal || s.DistanceAhead<15f)
        return p.Patience>55?AutonomousScene.CourtesySignals:
               AutonomousScene.ImpatientFlashes;
      if(proposal==AutonomousScene.CourtesySignals)
        return p.Patience>55?AutonomousScene.CautiousPulse:
                AutonomousScene.Hesitation;
      if(proposal==AutonomousScene.HornExchange ||
         proposal==AutonomousScene.ImpatientFlashes)
        return AutonomousScene.CourtesySignals;
      if(proposal==AutonomousScene.QuickDeparture)
        return AutonomousScene.CourtesySignals;
      return AutonomousScene.HornExchange;
    }
    public static CourtesyReply Reply(DriverProfile p,
      bool closeRoad,bool emergency,TrafficMode mode)
    {
      if(p==null || emergency)return CourtesyReply.None;
      if(closeRoad || p.Patience>68 || p.Law>82)
        return CourtesyReply.Indicator;
      if(p.Aggression>70 && p.Patience<42)
        return mode==TrafficMode.Chaos?CourtesyReply.HornAndIndicator:
                CourtesyReply.Horn;
      return p.Social>60?CourtesyReply.Indicator:CourtesyReply.Horn;
    }
    public static float HeadingChange(float oldHeading,float current)
    {
      float d=current-oldHeading;
      while(d>180f)d-=360f;
      while(d< -180f)d+=360f;
      return d;
    }
    public static bool TurnIndicator(float degrees,float speed,int sinceReaction,
      bool currentlyLit,bool trafficLight)
    {
      return !currentlyLit && !trafficLight && sinceReaction>=3800 &&
        speed>2.5f && speed<18f && Math.Abs(degrees)>=10f &&
        Math.Abs(degrees)<55f;
    }
    public static bool IsMissionProtected(bool mission,bool emergency,
      bool playerVehicle,bool enabled)
    {
      return enabled && !mission && !emergency && !playerVehicle;
    }
  }
}
