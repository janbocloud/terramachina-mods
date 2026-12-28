using System.Reflection;

namespace CreativeMode;

/// <summary>ゲームの非公開のメンバー。無ければ例外にして、その機能だけを止める</summary>
internal static class Reflect
{
	public const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

	public static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);

	public static MethodInfo Method(Type type, string name, params Type[] parameters) =>
		(parameters.Length == 0 ? type.GetMethods(Members).SingleOrDefault(m => m.Name == name) : type.GetMethod(name, Members, parameters))
		?? throw new MissingMethodException(type.Name, name);

	public static Type GameType(string name) => typeof(TerraMachina.Game).Assembly.GetType(name, throwOnError: true)!;
}
