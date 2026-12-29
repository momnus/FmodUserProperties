using UnrealBuildTool;

public class UEDemo : ModuleRules
{
	public UEDemo(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		// "FMODStudio" is required by FMODUserPropsLibrary
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "InputCore", "FMODStudio" });
	}
}
