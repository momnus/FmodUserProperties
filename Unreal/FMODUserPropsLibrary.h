// FMODUserPropsLibrary.h - reads FMOD Studio event User Properties from Blueprint and C++.
// Silent Corner, MIT. Checked against the FMOD for Unreal 2.03 sources (branch 2.03-UE5.5).
//
// The integration itself has no Blueprint node for User Properties: the event description
// (EventDescription) is not exposed to Blueprint. This library fills the gap.
//
// Setup:
//   1. Put the .h and .cpp into Source/<YourModule>/.
//   2. Add "FMODStudio" to PublicDependencyModuleNames in <YourModule>.Build.cs.
//   3. Replace YOURGAME_API with your module's export macro.

#pragma once

#include "CoreMinimal.h"
#include "Kismet/BlueprintFunctionLibrary.h"
#include "FMODUserPropsLibrary.generated.h"

class UFMODEvent;

UCLASS()
class YOURGAME_API UFMODUserPropsLibrary : public UBlueprintFunctionLibrary
{
    GENERATED_BODY()

public:
    /**
     * Number from a User Property. FMOD Studio stores every numeric value as a float.
     * @return false if the event is not found, the bank is not loaded, the property is missing or it is a string.
     */
    UFUNCTION(BlueprintCallable, Category = "Audio|FMOD|User Properties", meta = (DisplayName = "Get FMOD User Property (Float)"))
    static bool GetFMODUserPropertyFloat(const UFMODEvent* Event, const FString& Name, float DefaultValue, float& Value);

    /**
     * String from a User Property. A numeric property is returned too, as text.
     * @return false if the event is not found, the bank is not loaded or the property is missing.
     */
    UFUNCTION(BlueprintCallable, Category = "Audio|FMOD|User Properties", meta = (DisplayName = "Get FMOD User Property (String)"))
    static bool GetFMODUserPropertyString(const UFMODEvent* Event, const FString& Name, const FString& DefaultValue, FString& Value);

    /** Flag: a non-zero number, or the string true / yes / on. */
    UFUNCTION(BlueprintCallable, Category = "Audio|FMOD|User Properties", meta = (DisplayName = "Get FMOD User Property (Bool)"))
    static bool GetFMODUserPropertyBool(const UFMODEvent* Event, const FString& Name, bool DefaultValue, bool& Value);

    /** All properties of an event as "name -> value as a string". Handy for debugging and tables. */
    UFUNCTION(BlueprintCallable, Category = "Audio|FMOD|User Properties", meta = (DisplayName = "Get FMOD User Properties"))
    static void GetFMODUserProperties(const UFMODEvent* Event, TMap<FString, FString>& Properties);
};
