using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE LIGHT SPHERES' RECHARGE ON TALORUS. Level 33, the use trigger aiming at 58/21 holds hack 35 (recharge_lightbulbs,
        /// uw2 WORLDEV.C:1588): every light sphere on that square gets quality 0x3F and each thing there that is or holds one
        /// gets the lightning 0x1CC (put_effect(obj, 0xC, 4, 0, 0, tx, ty)). A spent sphere is put down there for the check.
        /// </summary>
        private void CheckUw2LightSpheres(CheckContext context)
        {
            Check.Group("The light spheres' recharge on Talorus (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("light spheres", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession before = Session;

            Session = import.Session;

            try
            {
                UWLevel level = import.Session.World.Levels[32];
                UWObject trigger = level.Masterlist.Find(o => o != null && o.ID == 0x1A2 && o.Quality == 58 && o.Owner == 21);
                UWObject sphere = level.GetTile(57, 22).ObjectsInTile.Find(o => o != null && o.ID == UWTrapRulesUw2.LightSphereId);

                if (trigger == null || sphere == null)
                {
                    Check.Fail("light spheres", "no trigger aiming at 58/21 or no sphere on 57/22 of level 33");

                    return;
                }

                // The sphere spent and carried over to the recharge square.
                level.GetTile(57, 22).ObjectsInTile.Remove(sphere);
                level.GetTile(58, 21).ObjectsInTile.Add(sphere);
                sphere.TileX = 58;
                sphere.TileY = 21;
                sphere.Quality = 3;

                FakeTrapHost host = new FakeTrapHost(_context, import, 32);

                Session.TrapRulesUw2.UseTrigger(null, trigger, UWTrapRulesUw2.UseMode, host);

                string log = string.Join(", ", host.Fake.Log);

                Check.Bool("light spheres: the switch's hack 35 recharges the sphere on 58/21 and flashes the lightning over it ("
                    + log + "; quality " + sphere.Quality + ")",
                    sphere.Quality == 0x3F && log.Contains("effect " + UWTrapRulesUw2.RechargeEffectId + " at "), true);
            }
            finally
            {
                Session = before;
            }
        }
    }
}
