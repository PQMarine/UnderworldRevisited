using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A RULE THAT WORKS ON A GAME BELONGS TO ITS SESSION: no static method of the core takes the session, its world, one of
    /// the hosts that give them, or the player's record. Such a method is one of a session's services (UWGameSession.Services.cs)
    /// or of the object it works on. What stays static takes plain values, a level, a thing or a file's bytes. The exceptions
    /// stand here with their reason.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Class.Method and why it is static all the same.</summary>
        private static readonly Dictionary<string, string> s_staticsWithSession = new Dictionary<string, string>
        {
            { "UWSaveCodec.Load", "makes the session, the one given is the one it replaces" },
            { "UWScopedWorld.With", "makes a world over another, an extension of IUWWorld" },
            { "UWInventoryWorkspace.Read", "a file's format: the workspace of PLAYER.DAT" },
            { "UWInventoryWorkspace.WriteInto", "a file's format: the workspace of PLAYER.DAT" }
        };

        private static void CheckSessionStatics()
        {
            Check.Group("Session statics (what works on a game is no static method)");

            const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            Type[] types = typeof(UWGameSession).Assembly.GetTypes();
            HashSet<Type> ofGame = new HashSet<Type>
            {
                typeof(UWGameSession), typeof(DataImport), typeof(IUWWorld), typeof(IUWWorldObjects), typeof(IUWWorldCreatures), typeof(IUWWorldBlows), typeof(UWSessionWorld), typeof(UWSessionPlayer), typeof(UWPlayerStore),
                typeof(UWPlayerFile), typeof(UWPlayerVitals), typeof(UWInventoryModel)
            };

            // An interface that gives one of these stands for it (the hosts and scenes).
            for (int before = 0; before != ofGame.Count;)
            {
                before = ofGame.Count;

                foreach (Type type in types)
                {
                    if (type.IsInterface && type.GetProperties().Any(property => ofGame.Contains(property.PropertyType)))
                        ofGame.Add(type);
                }
            }

            SortedSet<string> found = new SortedSet<string>(StringComparer.Ordinal);
            HashSet<string> met = new HashSet<string>();

            foreach (Type type in types)
            {
                foreach (MethodInfo method in type.GetMethods(Statics))
                {
                    // Lambdas and local functions are part of the method they stand in.
                    if (method.Name.Contains('<') || type.Name.Contains('<'))
                        continue;

                    if (!method.GetParameters().Any(parameter => IsOfGame(parameter.ParameterType, ofGame)))
                        continue;

                    string name = type.Name + "." + method.Name;

                    if (s_staticsWithSession.ContainsKey(name))
                        met.Add(name);
                    else
                        found.Add(name);
                }
            }

            Check.Bool("session statics: " + ofGame.Count + " types stand for a game", ofGame.Contains(typeof(IUWTrapHost)) && ofGame.Contains(typeof(IUWSpellHost)), true);
            Check.Str("session statics: static methods of the core that take one", string.Join(", ", found), "");
            Check.Str("session statics: exceptions no longer needed", string.Join(", ", s_staticsWithSession.Keys.Where(name => !met.Contains(name))), "");
        }

        /// <summary>Whether a parameter is one of the types, derived from one, or passes one by reference.</summary>
        private static bool IsOfGame(Type parameter, HashSet<Type> ofGame)
        {
            Type type = parameter.IsByRef ? parameter.GetElementType() : parameter;

            return ofGame.Contains(type) || ofGame.Any(one => one.IsClass && one.IsAssignableFrom(type))
                || type.GetInterfaces().Any(ofGame.Contains);
        }
    }
}
