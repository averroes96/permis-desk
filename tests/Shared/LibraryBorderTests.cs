using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace AutoEcole.Shared.Tests;

/// <summary>Compiled into each test project that references libraries of the program: it checks the ones it finds.</summary>
public class LibraryBorderTests
{
    [Fact]
    public void No_library_shares_a_tuple_with_the_program()
    {
        // The program targets .NET Framework 4.6.2, which has no tuple type, so it carries one. On a computer with .NET
        // Framework 4.8, a library gets the tuple of Windows instead: two different types for .NET, and the program stops
        // with a MissingMethodException. Neither the compiler nor a test on another runtime sees it.
        var libraries = Directory.GetFiles(AppContext.BaseDirectory, "AutoEcole.*.dll")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Where(name => !name.EndsWith(".Tests", StringComparison.Ordinal))
            .Select(name => Assembly.Load(name))
            .ToArray();

        Assert.NotEmpty(libraries);
        Assert.Empty(libraries.SelectMany(library => library.GetExportedTypes()).SelectMany(MembersWithTuples));
    }

    private static IEnumerable<string> MembersWithTuples(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var methods = type.GetMethods(all).Where(method => Visible(method) && (HasTuple(method.ReturnType) || TakesTuple(method))).Select(method => method.Name);
        var constructors = type.GetConstructors(all).Where(constructor => Visible(constructor) && TakesTuple(constructor)).Select(constructor => constructor.Name);
        var fields = type.GetFields(all).Where(field => (field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly) && HasTuple(field.FieldType)).Select(field => field.Name);
        return methods.Concat(constructors).Concat(fields).Select(name => type.FullName + "." + name);
    }

    private static bool Visible(MethodBase method) => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;

    private static bool TakesTuple(MethodBase method) => method.GetParameters().Any(parameter => HasTuple(parameter.ParameterType));

    private static bool HasTuple(Type type)
    {
        if (type.GetElementType() is { } element)
        {
            return HasTuple(element);
        }

        return type.IsGenericType &&
               (type.Name.StartsWith("ValueTuple`", StringComparison.Ordinal) || type.GetGenericArguments().Any(HasTuple));
    }
}
