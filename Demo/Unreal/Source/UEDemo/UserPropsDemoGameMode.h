// Demo for the article on FMOD User Properties.
// Press Play: the HUD explains what is on screen, shows the properties read from the banks
// through UFMODUserPropsLibrary (the same functions exposed to Blueprint) and lets you start events with keys.

#pragma once

#include "CoreMinimal.h"
#include "FMODBlueprintStatics.h"
#include "GameFramework/GameModeBase.h"
#include "GameFramework/HUD.h"
#include "UserPropsDemoGameMode.generated.h"

class UFMODEvent;

UCLASS()
class UEDEMO_API AUserPropsDemoHUD : public AHUD
{
	GENERATED_BODY()

public:
	virtual void BeginPlay() override;
	virtual void DrawHUD() override;

private:
	struct FTrack
	{
		FString Name, Title, Key;
		float Bpm = 0.f;
		int32 BeatsPerBar = 4;
		bool bFound = false;
		UFMODEvent* Event = nullptr;
	};

	struct FAmbience
	{
		FString Name, Settings;
		bool bUseOcclusion = false;
		UFMODEvent* Event = nullptr;
		FFMODEventInstance Instance;
		bool bPlaying = false;
	};

	void HandleKeys();
	void PlayTrack(int32 Index);
	void StopTrack();
	void ToggleAmbience(int32 Index);

	// Keeps the loaded event assets alive: the structs below hold plain pointers.
	UPROPERTY()
	TArray<TObjectPtr<UFMODEvent>> LoadedEvents;

	UFMODEvent* LoadEvent(const TCHAR* Folder, const TCHAR* Name);

	TArray<FTrack> Tracks;
	TArray<FAmbience> Ambiences;
	TArray<FString> VoiceLines, EdgeLines;

	FFMODEventInstance MusicInstance;
	int32 PlayingTrack = INDEX_NONE;
	float MusicStart = 0.f;
	bool bShowEdgeCases = false;
	bool bBanksMissing = false;

	float ShotAt = 0.f;
	bool bShotRequested = false;
	bool bQuitRequested = false;
};

UCLASS()
class UEDEMO_API AUserPropsDemoGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	AUserPropsDemoGameMode();
};
