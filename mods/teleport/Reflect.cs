using System.Reflection;

namespace Teleport;

/// <summary>ゲームの非公開のメンバー。無ければ例外にして、この MOD を止める</summary>
internal static class Reflect
{
	public const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

	public static FieldInfo Field(Type type, string name) => type.GetField(name, Members) ?? throw new MissingFieldException(type.Name, name);

	public static MethodInfo Method(Type type, string name) => type.GetMethods(Members).SingleOrDefault(m => m.Name == name) ?? throw new MissingMethodException(type.Name, name);
}
