// Microsoft / System (The ones ImplicitUsings might miss depending on your SDK)
global using Microsoft.Extensions.DependencyInjection;
global using System.Diagnostics;
global using System.Threading;
global using System.Threading.Tasks;
// MonoGame defines its own versions of these, and both namespaces are imported, so these aliases make System.Numerics the one meant everywhere. An alias takes priority over a type a namespace import brings in.
global using Vector2 = System.Numerics.Vector2;
global using Vector3 = System.Numerics.Vector3;
global using Vector4 = System.Numerics.Vector4;
global using Quaternion = System.Numerics.Quaternion;
global using Plane = System.Numerics.Plane;
// MonoGame / XNA (You use these in almost every UI and State file)
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Input;

// Your Internal Shared Logic (Used by States and Managers)
global using CrimeCity.Shared.Managers;
global using CrimeCity.Shared.Data;
global using CrimeCity.Shared.Physics;
global using CrimeCity.Shared.Logging;

// Your Utility Library
global using Spear;
global using Spear.Utils;
global using Spear.States;
