// FMODUserPropsLibrary.cpp - see the comment in the header.

#include "FMODUserPropsLibrary.h"

#include "FMODEvent.h"
#include "FMODStudioModule.h"
#include "fmod_studio.hpp"

namespace
{
    // EFMODSystemContext::Max means "pick for me": in game and PIE it is the runtime system,
    // in the editor - the auditioning system (the plugin loads the banks into it on its own).
    // The plugin itself gets the event description the same way in UFMODEvent::GetParameterDescriptions.
    FMOD::Studio::EventDescription* FindDescription(const UFMODEvent* Event)
    {
        if (!IsValid(Event) || !IFMODStudioModule::IsAvailable())
        {
            return nullptr;
        }
        return IFMODStudioModule::Get().GetEventDescription(Event, EFMODSystemContext::Max);
    }

    // The native getUserProperty(name) is case-sensitive ("BPM" != "bpm").
    // Iterate the properties ourselves and compare names case-insensitively,
    // so the behavior matches the Unity helper from this same kit.
    bool FindProperty(const UFMODEvent* Event, const FString& Name, FMOD_STUDIO_USER_PROPERTY& OutProperty)
    {
        FMOD::Studio::EventDescription* Description = FindDescription(Event);
        if (Description == nullptr)
        {
            return false;
        }

        int32 Count = 0;
        if (Description->getUserPropertyCount(&Count) != FMOD_OK)
        {
            return false;
        }

        for (int32 Index = 0; Index < Count; ++Index)
        {
            FMOD_STUDIO_USER_PROPERTY Property;
            if (Description->getUserPropertyByIndex(Index, &Property) == FMOD_OK
                && Name.Equals(UTF8_TO_TCHAR(Property.name), ESearchCase::IgnoreCase))
            {
                OutProperty = Property;
                return true;
            }
        }
        return false;
    }

    // name and stringvalue are const char* into FMOD memory. Do not keep the pointer,
    // copy into an FString right away.
    FString ValueToString(const FMOD_STUDIO_USER_PROPERTY& Property)
    {
        switch (Property.type)
        {
            case FMOD_STUDIO_USER_PROPERTY_TYPE_INTEGER:
                return FString::FromInt(Property.intvalue);
            case FMOD_STUDIO_USER_PROPERTY_TYPE_BOOLEAN:
                return Property.boolvalue ? TEXT("true") : TEXT("false");
            case FMOD_STUDIO_USER_PROPERTY_TYPE_FLOAT:
                return FString::SanitizeFloat(Property.floatvalue);
            case FMOD_STUDIO_USER_PROPERTY_TYPE_STRING:
                return FString(UTF8_TO_TCHAR(Property.stringvalue));
            default:
                return FString();
        }
    }
}

bool UFMODUserPropsLibrary::GetFMODUserPropertyFloat(const UFMODEvent* Event, const FString& Name, float DefaultValue, float& Value)
{
    Value = DefaultValue;

    FMOD_STUDIO_USER_PROPERTY Property;
    if (!FindProperty(Event, Name, Property))
    {
        return false;
    }

    // Union: read only the field that matches type.
    switch (Property.type)
    {
        case FMOD_STUDIO_USER_PROPERTY_TYPE_FLOAT:
            Value = Property.floatvalue;
            return true;
        case FMOD_STUDIO_USER_PROPERTY_TYPE_INTEGER:
            Value = static_cast<float>(Property.intvalue);
            return true;
        case FMOD_STUDIO_USER_PROPERTY_TYPE_BOOLEAN:
            Value = Property.boolvalue ? 1.0f : 0.0f;
            return true;
        default:
            return false;
    }
}

bool UFMODUserPropsLibrary::GetFMODUserPropertyString(const UFMODEvent* Event, const FString& Name, const FString& DefaultValue, FString& Value)
{
    Value = DefaultValue;

    FMOD_STUDIO_USER_PROPERTY Property;
    if (!FindProperty(Event, Name, Property))
    {
        return false;
    }

    Value = ValueToString(Property);
    return true;
}

bool UFMODUserPropsLibrary::GetFMODUserPropertyBool(const UFMODEvent* Event, const FString& Name, bool DefaultValue, bool& Value)
{
    Value = DefaultValue;

    FMOD_STUDIO_USER_PROPERTY Property;
    if (!FindProperty(Event, Name, Property))
    {
        return false;
    }

    switch (Property.type)
    {
        case FMOD_STUDIO_USER_PROPERTY_TYPE_BOOLEAN:
            Value = Property.boolvalue != 0;
            return true;
        case FMOD_STUDIO_USER_PROPERTY_TYPE_INTEGER:
            Value = Property.intvalue != 0;
            return true;
        case FMOD_STUDIO_USER_PROPERTY_TYPE_FLOAT:
            Value = !FMath::IsNearlyZero(Property.floatvalue);
            return true;
        case FMOD_STUDIO_USER_PROPERTY_TYPE_STRING:
        {
            const FString Text = FString(UTF8_TO_TCHAR(Property.stringvalue)).TrimStartAndEnd();
            Value = Text.Equals(TEXT("true"), ESearchCase::IgnoreCase)
                || Text.Equals(TEXT("yes"), ESearchCase::IgnoreCase)
                || Text.Equals(TEXT("on"), ESearchCase::IgnoreCase);
            return true;
        }
        default:
            return false;
    }
}

void UFMODUserPropsLibrary::GetFMODUserProperties(const UFMODEvent* Event, TMap<FString, FString>& Properties)
{
    Properties.Reset();

    FMOD::Studio::EventDescription* Description = FindDescription(Event);
    if (Description == nullptr)
    {
        return;
    }

    int32 Count = 0;
    if (Description->getUserPropertyCount(&Count) != FMOD_OK)
    {
        return;
    }

    for (int32 Index = 0; Index < Count; ++Index)
    {
        FMOD_STUDIO_USER_PROPERTY Property;
        if (Description->getUserPropertyByIndex(Index, &Property) == FMOD_OK)
        {
            Properties.Add(FString(UTF8_TO_TCHAR(Property.name)), ValueToString(Property));
        }
    }
}
