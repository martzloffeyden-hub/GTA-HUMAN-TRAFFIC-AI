using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Chrono;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace HumanTrafficAI
{
  // V5 "Road Law": every driver knows the posted limit of the road he is on and drives
  // his own speed around it (rain, fog, rush hour). Some are drunk at night and weave, some look
  // at their phone and drift. Everyone stops for sirens. Police cars pull over speeders and
  // drunks: lights on, the car pulls to the kerb, the officer walks to the window.
  public sealed partial class HumanTrafficScript
  {
    private sealed class LawState
    {
      public Vehicle V; public int Limit; public float Personal,Seed,Bias;
      public bool Drunk,Distracted; public int NextStreet,NextDrift,DriftUntil,YieldUntil;
    }
    private sealed class TrafficStop
    {
      public Vehicle Cop,Car; public Ped Officer,Driver;
      public int Stage,NextAt; public bool Drunk; public float OverKmh; public Vector3 Spot;
    }

    private readonly Dictionary<int,LawState> law=new Dictionary<int,LawState>();
    private readonly List<Vehicle> sirens=new List<Vehicle>();
    private TrafficStop stop;
    private int nextLaw,nextSirens,nextStopSearch,limitStreetAt,shownLimit;
    private int lawDrunks,lawStops,lawYields;
    private TextElement limitText;

    // Vehicles busy with a police stop or a siren are left alone by the rest of the AI.
    private bool RoadLawOwns(int handle)
    {
      if(stop!=null&&((stop.Car!=null&&stop.Car.Handle==handle)||(stop.Cop!=null&&stop.Cop.Handle==handle)))return true;
      LawState s;
      return law.TryGetValue(handle,out s)&&s.YieldUntil>Game.GameTime;
    }

    private LawState LawFor(Vehicle v,DriverProfile p)
    {
      LawState s;
      if(!law.TryGetValue(v.Handle,out s))
      {
        s=new LawState{V=v,Seed=(float)(rng.NextDouble()*10.0),Limit=48};
        s.Personal=RoadLawPolicy.PersonalOverspeed(p.Aggression,p.Law);
        s.Drunk=RoadLawPolicy.Drunk(GameClock.Hour,rng.NextDouble());
        s.Distracted=!s.Drunk&&RoadLawPolicy.Distracted(rng.NextDouble());
        s.NextDrift=Game.GameTime+5000+rng.Next(20000);
        if(s.Drunk)lawDrunks++;
        law[v.Handle]=s;
      }
      int now=Game.GameTime;
      if(now>=s.NextStreet)
      {
        s.NextStreet=now+3000;
        s.Limit=RoadLawPolicy.LimitKmh(RoadLawPolicy.Classify(World.GetStreetName(v.Position)));
      }
      return s;
    }

    // The personality picked a speed; the law and the weather bound it.
    private void RoadLawAdjust(Vehicle v,DriverProfile p,Decision d)
    {
      LawState s=LawFor(v,p);
      int hour=GameClock.Hour;
      float rain=Function.Call<float>(Hash.GET_RAIN_LEVEL);
      float kmh=RoadLawPolicy.TargetKmh(s.Limit,s.Personal,rain,World.Weather==Weather.Foggy,
        hour>=22||hour<5,RoadLawPolicy.RushHour(hour),s.Drunk);
      float legal=kmh/3.6f;
      // Keep the AI's own slowdowns (queue, crash, light); otherwise drive the realistic speed.
      if(d.CruiseSpeed>=legal*.6f)d.CruiseSpeed=legal;
      if(s.Drunk)d.DrivingFlags=1074528293; // rushed: ignores lights, cuts through traffic
    }

    private void UpdateRoadLaw(Ped player,int now)
    {
      DrawLimit(player,now);
      if(now<nextLaw)return;
      nextLaw=now+250;
      if(now>=nextSirens)
      {
        nextSirens=now+500;
        sirens.Clear();
        foreach(Vehicle e in World.GetNearbyVehicles(player.Position,120f))
          if(e!=null&&e.Exists()&&e.IsSirenActive&&(stop==null||e!=stop.Cop))sirens.Add(e);
      }
      var gone=new List<int>();
      float t=now/1000f;
      foreach(KeyValuePair<int,LawState> kv in law)
      {
        LawState s=kv.Value;
        Vehicle v=s.V;
        Ped d=v!=null&&v.Exists()?v.Driver:null;
        if(d==null||!d.Exists()||d.IsDead||d.IsPlayer||v.IsDead)
        {   // you took the wheel: no drunk weave or phone drift on your car
          if(v!=null&&v.Exists()&&(s.Drunk||s.Distracted))Steer(v,0f);
          gone.Add(kv.Key);continue;
        }
        if(v.Position.DistanceTo(player.Position)>220f){Steer(v,0f);gone.Add(kv.Key);continue;}
        // Make way for sirens: stop in lane until they are past.
        foreach(Vehicle e in sirens)
        {
          if(e==v)continue;
          Vector3 rel=v.Position-e.Position;
          if(!RoadLawPolicy.InPathOf(rel.X,rel.Y,e.ForwardVector.X,e.ForwardVector.Y))continue;
          if(s.YieldUntil<now)lawYields++;
          s.YieldUntil=now+2500;
          Function.Call(Hash.SET_DRIVE_TASK_CRUISE_SPEED,d,0f);
          break;
        }
        if(s.Drunk)Steer(v,RoadLawPolicy.Weave(t,s.Seed));
        else if(s.Distracted)
        {
          if(now>=s.NextDrift){s.NextDrift=now+15000+rng.Next(20000);s.DriftUntil=now+1200;s.Bias=rng.Next(2)==0?.08f:-.08f;}
          Steer(v,now<s.DriftUntil?s.Bias:0f);
        }
      }
      foreach(int k in gone)law.Remove(k);
      if(Game.Player.Wanted.WantedLevel>0){if(stop!=null)EndStop(false);return;}
      if(stop==null&&now>=nextStopSearch){nextStopSearch=now+15000;FindStop(player,now);}
      if(stop!=null)StopTick(player,now);
    }

    private static void Steer(Vehicle v,float bias)
    {
      Function.Call(Hash.SET_VEHICLE_STEER_BIAS,v,bias);
    }

    // =================================================================== police traffic stops
    private void FindStop(Ped player,int now)
    {
      foreach(Vehicle cop in World.GetNearbyVehicles(player.Position,160f))
      {
        if(cop==null||!cop.Exists()||cop.IsDead||cop.IsSirenActive||cop.ClassType!=VehicleClass.Emergency)continue;
        Ped officer=cop.Driver;
        if(officer==null||!officer.Exists()||officer.IsDead||officer.PedType!=PedType.Cop||officer.IsInCombat)continue;
        LawState best=null;float bestD=70f;
        foreach(LawState s in law.Values)
        {
          Vehicle v=s.V;
          if(v==null||!v.Exists()||v==cop||v.ClassType==VehicleClass.Emergency||v.Driver==null||v.Driver.IsPersistent)continue;
          float kmh=v.Speed*3.6f;
          if(!s.Drunk&&!RoadLawPolicy.Speeding(kmh,s.Limit))continue;
          Vector3 rel=v.Position-cop.Position;
          float dist=rel.Length();
          if(dist>=bestD||Vector3.Dot(rel,cop.ForwardVector)<=0f)continue;
          best=s;bestD=dist;
        }
        if(best==null)continue;
        stop=new TrafficStop{Cop=cop,Car=best.V,Officer=officer,Driver=best.V.Driver,Drunk=best.Drunk,
          OverKmh=Math.Max(0f,best.V.Speed*3.6f-best.Limit),NextAt=now+4000};
        cop.IsSirenActive=true;
        Function.Call(Hash.TASK_VEHICLE_ESCORT,officer,cop,best.V,-1,25f,786468,8f,0,20f);
        lawStops++;
        Log("ROADLAW stop "+(best.Drunk?"drunk":"speed +"+(int)stop.OverKmh));
        return;
      }
    }

    private void StopTick(Ped player,int now)
    {
      TrafficStop s=stop;
      bool ok=s.Cop.Exists()&&s.Car.Exists()&&s.Officer.Exists()&&s.Driver.Exists()&&!s.Officer.IsDead&&!s.Driver.IsDead&&!s.Driver.IsFleeing;
      if(!ok){EndStop(false);return;}
      switch(s.Stage)
      {
        case 0: // lights behind you for a few seconds, then pull to the kerb
          if(now<s.NextAt)return;
          Vector3 ahead=s.Car.Position+s.Car.ForwardVector*35f;
          OutputArgument side=new OutputArgument();
          s.Spot=Function.Call<bool>(Hash.GET_POSITION_BY_SIDE_OF_ROAD,ahead.X,ahead.Y,ahead.Z,1,side)?side.GetResult<Vector3>():ahead+s.Car.RightVector*3f;
          Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD,s.Driver,s.Car,s.Spot.X,s.Spot.Y,s.Spot.Z,8f,1,s.Car.Model.Hash,786603,3f,1f);
          s.Car.IsLeftIndicatorLightOn=true;s.Car.IsRightIndicatorLightOn=true;
          s.Stage=1;s.NextAt=now+20000;
          break;
        case 1: // stopped: the patrol car parks behind
          if(s.Car.Speed>.5f&&now<s.NextAt)return;
          Vector3 behind=s.Car.Position-s.Car.ForwardVector*8f;
          Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD,s.Officer,s.Cop,behind.X,behind.Y,behind.Z,6f,1,s.Cop.Model.Hash,786603,2f,1f);
          s.Stage=2;s.NextAt=now+12000;
          break;
        case 2:
          if(s.Cop.Speed>.5f&&now<s.NextAt)return;
          Function.Call(Hash.TASK_LEAVE_VEHICLE,s.Officer,s.Cop,0);
          s.Stage=3;s.NextAt=now+3000;
          break;
        case 3: // walk to the driver's window
          if(now<s.NextAt)return;
          s.Officer.Task.FollowNavMeshTo(s.Car.Position-s.Car.RightVector*1.4f,PedMoveBlendRatio.Walk,15000,.6f,(FollowNavMeshFlags)0,40000f);
          s.Stage=4;s.NextAt=now+10000;
          break;
        case 4: // licence and registration
          if(now<s.NextAt&&s.Officer.Position.DistanceTo(s.Car.Position)>2.6f)return;
          s.Officer.Task.TurnTo(s.Driver,1500);
          s.Officer.Task.StartScenarioInPlace("CODE_HUMAN_POLICE_INVESTIGATE",0,true);
          Function.Call(Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE,s.Driver,"GENERIC_SHOCKED_MED","SPEECH_PARAMS_FORCE",0);
          if(player.Position.DistanceTo(s.Car.Position)<45f)
            Notify("~b~Traffic stop~w~ : "+(s.Drunk?"drunk driver, vehicle immobilised.":
              "speeding (+"+(int)s.OverKmh+" km/h), fine of $"+RoadLawPolicy.FineDollars(s.OverKmh)+"."));
          s.Stage=5;s.NextAt=now+22000;
          break;
        case 5: // back to the car; a drunk driver has to step out
          if(now<s.NextAt)return;
          s.Officer.Task.ClearAll();
          Function.Call(Hash.TASK_ENTER_VEHICLE,s.Officer,s.Cop,15000,-1,1f,1,0);
          if(s.Drunk){Function.Call(Hash.TASK_LEAVE_VEHICLE,s.Driver,s.Car,0);s.Driver.Task.HandsUp(15000);}
          s.Stage=6;s.NextAt=now+10000;
          break;
        default:
          if(now<s.NextAt)return;
          EndStop(true);
          break;
      }
    }

    private void EndStop(bool finished)
    {
      TrafficStop s=stop;
      stop=null;
      if(s==null)return;
      if(s.Cop!=null&&s.Cop.Exists())
      {
        s.Cop.IsSirenActive=false;
        if(s.Officer!=null&&s.Officer.Exists()&&s.Officer.IsAlive&&s.Officer.IsInVehicle(s.Cop))
          Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER,s.Officer,s.Cop,15f,786603);
      }
      if(s.Car!=null&&s.Car.Exists())
      {
        s.Car.IsLeftIndicatorLightOn=false;s.Car.IsRightIndicatorLightOn=false;
        if(s.Driver!=null&&s.Driver.Exists()&&s.Driver.IsAlive&&s.Driver.IsInVehicle(s.Car)&&!(finished&&s.Drunk))
          Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER,s.Driver,s.Car,12f,786603);
      }
    }

    // =================================================================== speed limit sign
    private void DrawLimit(Ped player,int now)
    {
      Vehicle v=player.CurrentVehicle;
      if(v==null||!v.Exists()||!config.ShowSpeedLimit)return;
      if(now>=limitStreetAt)
      {
        limitStreetAt=now+1000;
        shownLimit=RoadLawPolicy.LimitKmh(RoadLawPolicy.Classify(World.GetStreetName(player.Position)));
      }
      if(limitText==null)limitText=new TextElement("",new PointF(250f,668f),.42f,Color.White,GTA.UI.Font.ChaletLondon,Alignment.Left,true,false);
      float kmh=v.Speed*3.6f;
      limitText.Color=kmh>shownLimit+10?Color.FromArgb(255,255,80,70):Color.FromArgb(230,255,255,255);
      limitText.Caption="LIMIT "+shownLimit+"  |  "+(int)kmh+" km/h";
      limitText.Draw();
    }

    private void ClearRoadLaw()
    {
      foreach(LawState s in law.Values)if(s.V!=null&&s.V.Exists()&&(s.Drunk||s.Distracted))Steer(s.V,0f);
      law.Clear();
      if(stop!=null)EndStop(false);
    }
  }
}
