using System.Reflection;

namespace DeepCloner.Core.Helpers;

internal static class StaticMethodInfos
{
    internal static class DeepCloneStateMethods
    {
        internal static MethodInfo AddKnownRef { get; } = typeof(DeepCloneState).GetMethod(nameof(DeepCloneState.AddKnownRef))!;
    }

    internal static class DeepClonerGeneratorMethods
    {
        internal static MethodInfo CloneStructInternal { get; } =
            typeof(DeepClonerGenerator).GetMethod(nameof(DeepClonerGenerator.CloneStructInternal),
                                                  BindingFlags.NonPublic | BindingFlags.Static)!;

        internal static MethodInfo CloneClassFieldInternal { get; } =
            typeof(DeepClonerGenerator).GetMethod(nameof(DeepClonerGenerator.CloneClassFieldInternal),
                                                  BindingFlags.NonPublic | BindingFlags.Static)!;
    }
}
