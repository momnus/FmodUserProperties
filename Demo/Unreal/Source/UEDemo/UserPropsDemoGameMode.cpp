#include "UserPropsDemoGameMode.h"

#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "FMODEvent.h"
#include "FMODUserPropsLibrary.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "Kismet/KismetSystemLibrary.h"
#include "Misc/CommandLine.h"
#include "UnrealClient.h"

DEFINE_LOG_CATEGORY_STATIC(LogUserPropsDemo, Log, All);

namespace
{
	const FLinearColor Accent(1.f, 0.72f, 0.2f);
	const FLinearColor Dim(0.62f, 0.68f, 0.76f);
	const FLinearColor Good(0.49f, 0.99f, 0.6f);
	const FLinearColor Bad(1.f, 0.48f, 0.42f);
}

AUserPropsDemoGameMode::AUserPropsDemoGameMode()
{
	HUDClass = AUserPropsDemoHUD::StaticClass();
	DefaultPawnClass = nullptr;
}

UFMODEvent* AUserPropsDemoHUD::LoadEvent(const TCHAR* Folder, const TCHAR* Name)
{
	const FString Path = FString::Printf(TEXT("/Game/FMOD/Events/%s/%s.%s"), Folder, Name, Name);
	UFMODEvent* Event = LoadObject<UFMODEvent>(nullptr, *Path);
	if (Event != nullptr)
	{
		LoadedEvents.Add(Event);
	}
	return Event;
}

void AUserPropsDemoHUD::BeginPlay()
{
	Super::BeginPlay();

	// 1. Music: typed getters
	for (const TCHAR* Name : { TEXT("NightRun"), TEXT("SlowDawn") })
	{
		FTrack Track;
		Track.Name = Name;
		Track.Event = LoadEvent(TEXT("Music"), Name);
		float Beats = 4.f;
		Track.bFound = UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Track.Event, TEXT("bpm"), 120.f, Track.Bpm);
		UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Track.Event, TEXT("beats_per_bar"), 4.f, Beats);
		UFMODUserPropsLibrary::GetFMODUserPropertyString(Track.Event, TEXT("key"), TEXT("?"), Track.Key);
		UFMODUserPropsLibrary::GetFMODUserPropertyString(Track.Event, TEXT("title"), TEXT("?"), Track.Title);
		Track.BeatsPerBar = FMath::Max(1, FMath::RoundToInt(Beats));
		UE_LOG(LogUserPropsDemo, Display, TEXT("Music %s: title \"%s\" bpm %.0f beats_per_bar %d key %s [%s]"),
			Name, *Track.Title, Track.Bpm, Track.BeatsPerBar, *Track.Key, Track.bFound ? TEXT("found") : TEXT("NOT FOUND"));
		Tracks.Add(Track);
	}
	bBanksMissing = !Tracks[0].bFound;

	// 2. Unit voice-over: linking the event to the game database
	for (const TCHAR* Name : { TEXT("Unit_Knight"), TEXT("Unit_Archer"), TEXT("Herald") })
	{
		UFMODEvent* Event = LoadEvent(TEXT("VO"), Name);
		float UnitId = 0.f; FString Group, Prefix;
		UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Event, TEXT("unit_id"), 0.f, UnitId);
		UFMODUserPropsLibrary::GetFMODUserPropertyString(Event, TEXT("voice_group"), TEXT("unit"), Group);
		UFMODUserPropsLibrary::GetFMODUserPropertyString(Event, TEXT("voice_prefix"), TEXT(""), Prefix);
		VoiceLines.Add(FString::Printf(TEXT("%s|unit_id %.0f|voice_group %s|voice_prefix %s"), Name, UnitId, *Group, *Prefix));
		UE_LOG(LogUserPropsDemo, Display, TEXT("Voice %s"), *VoiceLines.Last());
	}

	// 3. Occlusion: flag + settings, all properties at once
	for (const TCHAR* Name : { TEXT("Generator"), TEXT("Drip"), TEXT("Wind") })
	{
		FAmbience Ambience;
		Ambience.Name = Name;
		Ambience.Event = LoadEvent(TEXT("Ambience"), Name);
		UFMODUserPropsLibrary::GetFMODUserPropertyBool(Ambience.Event, TEXT("use_occlusion"), false, Ambience.bUseOcclusion);
		TMap<FString, FString> Props;
		UFMODUserPropsLibrary::GetFMODUserProperties(Ambience.Event, Props);
		Props.KeySort([](const FString& A, const FString& B) { return A < B; });
		for (const TPair<FString, FString>& Pair : Props)
		{
			if (Pair.Key != TEXT("use_occlusion"))
			{
				Ambience.Settings += FString::Printf(TEXT("%s = %s     "), *Pair.Key, *Pair.Value);
			}
		}
		UE_LOG(LogUserPropsDemo, Display, TEXT("Ambience %s: use_occlusion %d  %s"), Name, Ambience.bUseOcclusion ? 1 : 0, *Ambience.Settings);
		Ambiences.Add(Ambience);
	}

	// 4. Edge cases
	{
		UFMODEvent* Night = Tracks[0].Event;
		float Value = 0.f;
		const bool bUpper = UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Night, TEXT("BPM"), -1.f, Value);
		EdgeLines.Add(FString::Printf(TEXT("\"BPM\" instead of \"bpm\"|%s, value %.0f  (the library ignores case)"), bUpper ? TEXT("found") : TEXT("not found"), Value));
		const bool bMissing = UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Night, TEXT("no_such_property"), 77.f, Value);
		EdgeLines.Add(FString::Printf(TEXT("missing property|%s, default %.0f"), bMissing ? TEXT("found") : TEXT("not found"), Value));
		const bool bWrongType = UFMODUserPropsLibrary::GetFMODUserPropertyFloat(Night, TEXT("title"), -1.f, Value);
		EdgeLines.Add(FString::Printf(TEXT("float getter on a string property|%s, default %.0f"), bWrongType ? TEXT("found") : TEXT("not found"), Value));

		TMap<FString, FString> Probe;
		UFMODUserPropsLibrary::GetFMODUserProperties(LoadEvent(TEXT("Test"), TEXT("TypeProbe")), Probe);
		EdgeLines.Add(FString::Printf(TEXT("typed 0042 in FMOD Studio|number %s"), Probe.Contains(TEXT("leading_zero")) ? *Probe[TEXT("leading_zero")] : TEXT("?")));
		EdgeLines.Add(FString::Printf(TEXT("typed true in FMOD Studio|string \"%s\""), Probe.Contains(TEXT("flag_text")) ? *Probe[TEXT("flag_text")] : TEXT("?")));
		for (const FString& Line : EdgeLines)
		{
			UE_LOG(LogUserPropsDemo, Display, TEXT("Edge %s"), *Line);
		}
	}

	// Screenshot run for the article: something must be playing and the edge cases must be on screen.
	if (FParse::Param(FCommandLine::Get(), TEXT("DemoAuto")) || FString(FCommandLine::Get()).Contains(TEXT("-DemoShot=")))
	{
		PlayTrack(0);
		ToggleAmbience(0);
		bShowEdgeCases = true;
	}
	ShotAt = GetWorld()->GetTimeSeconds() + 3.2f;
}

void AUserPropsDemoHUD::PlayTrack(int32 Index)
{
	StopTrack();
	if (!Tracks.IsValidIndex(Index) || Tracks[Index].Event == nullptr)
	{
		return;
	}
	MusicInstance = UFMODBlueprintStatics::PlayEvent2D(this, Tracks[Index].Event, true);
	PlayingTrack = Index;
	MusicStart = GetWorld()->GetTimeSeconds();
}

void AUserPropsDemoHUD::StopTrack()
{
	if (PlayingTrack != INDEX_NONE)
	{
		UFMODBlueprintStatics::EventInstanceStop(MusicInstance, true);
		PlayingTrack = INDEX_NONE;
	}
}

void AUserPropsDemoHUD::ToggleAmbience(int32 Index)
{
	if (!Ambiences.IsValidIndex(Index) || Ambiences[Index].Event == nullptr)
	{
		return;
	}
	FAmbience& Ambience = Ambiences[Index];
	if (Ambience.bPlaying)
	{
		UFMODBlueprintStatics::EventInstanceStop(Ambience.Instance, true);
	}
	else
	{
		Ambience.Instance = UFMODBlueprintStatics::PlayEvent2D(this, Ambience.Event, true);
	}
	Ambience.bPlaying = !Ambience.bPlaying;
}

void AUserPropsDemoHUD::HandleKeys()
{
	APlayerController* Controller = GetOwningPlayerController();
	if (Controller == nullptr)
	{
		return;
	}
	if (Controller->WasInputKeyJustPressed(EKeys::One)) { PlayTrack(0); }
	if (Controller->WasInputKeyJustPressed(EKeys::Two)) { PlayTrack(1); }
	if (Controller->WasInputKeyJustPressed(EKeys::G)) { ToggleAmbience(0); }
	if (Controller->WasInputKeyJustPressed(EKeys::H)) { ToggleAmbience(1); }
	if (Controller->WasInputKeyJustPressed(EKeys::Tab)) { bShowEdgeCases = !bShowEdgeCases; }
	if (Controller->WasInputKeyJustPressed(EKeys::Zero))
	{
		StopTrack();
		for (int32 i = 0; i < Ambiences.Num(); i++)
		{
			if (Ambiences[i].bPlaying) { ToggleAmbience(i); }
		}
	}
}

void AUserPropsDemoHUD::DrawHUD()
{
	Super::DrawHUD();
	HandleKeys();

	// The layout is drawn for 1280x720 and scaled to the viewport.
	const float S = FMath::Min(Canvas->SizeX / 1280.f, Canvas->SizeY / 720.f);
	UFont* Font = GEngine->GetMediumFont();
	auto Text = [&](const FString& String, const FLinearColor& Color, float X, float Y, float Scale = 1.2f)
	{
		DrawText(String, Color, X * S, Y * S, Font, Scale * S);
	};

	DrawRect(FLinearColor(0.03f, 0.04f, 0.06f, 1.f), 0.f, 0.f, Canvas->SizeX, Canvas->SizeY);
	Text(TEXT("FMOD User Properties  ->  Unreal Engine"), Accent, 28.f, 18.f, 1.7f);
	Text(TEXT("Everything below is read from the FMOD banks at runtime by UFMODUserPropsLibrary. The same four functions are Blueprint nodes."), Dim, 28.f, 52.f, 1.05f);

	DrawRect(FLinearColor(0.07f, 0.09f, 0.12f, 1.f), 20.f * S, 78.f * S, 1240.f * S, 34.f * S);
	Text(TEXT("KEYS:    1 / 2  play a music track        G / H  generator / drip on and off        0  stop everything        Tab  edge cases"), FLinearColor::White, 28.f, 85.f, 1.15f);

	if (bBanksMissing)
	{
		Text(TEXT("FMOD banks or event assets were not found."), Bad, 28.f, 150.f, 1.6f);
		Text(TEXT("Build the banks in FMOD Studio (File > Build) from Demo/FmodProject into Content/FMOD, restart the editor and press Play again."), FLinearColor::White, 28.f, 184.f, 1.15f);
		Text(TEXT("Step by step: README, section \"UE demo\"."), Dim, 28.f, 210.f, 1.15f);
		return;
	}

	float Y = 130.f;
	const float Now = GetWorld()->GetTimeSeconds();

	// ---- music
	Text(TEXT("MUSIC     nodes: Get FMOD User Property (Float), Get FMOD User Property (String)"), Dim, 28.f, Y); Y += 28.f;
	for (int32 i = 0; i < Tracks.Num(); i++)
	{
		const FTrack& Track = Tracks[i];
		const bool bPlaying = i == PlayingTrack;
		const FLinearColor Color = bPlaying ? FLinearColor::White : FLinearColor(0.8f, 0.83f, 0.88f);
		const float BeatSeconds = Track.Bpm > 0.f ? 60.f / Track.Bpm : 0.f;
		Text(FString::Printf(TEXT("[%d]"), i + 1), Accent, 40.f, Y);
		Text(Track.Name, Color, 80.f, Y);
		Text(FString::Printf(TEXT("title \"%s\""), *Track.Title), Color, 190.f, Y);
		Text(FString::Printf(TEXT("bpm %.0f"), Track.Bpm), Color, 380.f, Y);
		Text(FString::Printf(TEXT("beats_per_bar %d"), Track.BeatsPerBar), Color, 470.f, Y);
		Text(FString::Printf(TEXT("key %s"), *Track.Key), Color, 620.f, Y);
		Text(FString::Printf(TEXT("-> beat %.3f s"), BeatSeconds), Dim, 700.f, Y);
		if (bPlaying && BeatSeconds > 0.f)
		{
			// The metronome is computed from bpm and beats_per_bar, there are no track callbacks here.
			const float Elapsed = Now - MusicStart;
			const int32 Beat = FMath::FloorToInt(Elapsed / BeatSeconds) % Track.BeatsPerBar;
			Text(TEXT("playing"), Good, 850.f, Y);
			for (int32 b = 0; b < Track.BeatsPerBar; b++)
			{
				DrawRect(b == Beat ? Accent : FLinearColor(0.25f, 0.28f, 0.33f), (930.f + b * 30.f) * S, (Y + 1.f) * S, 22.f * S, 22.f * S);
			}
		}
		Y += 28.f;
	}

	// ---- unit voice
	Y += 16.f;
	Text(TEXT("UNIT VOICE     the game finds the event by unit_id, nobody keeps a \"unit - event\" table by hand"), Dim, 28.f, Y); Y += 28.f;
	for (const FString& Line : VoiceLines)
	{
		TArray<FString> Cells;
		Line.ParseIntoArray(Cells, TEXT("|"));
		const float Columns[] = { 80.f, 250.f, 400.f, 620.f };
		for (int32 c = 0; c < Cells.Num() && c < 4; c++)
		{
			Text(Cells[c], FLinearColor(0.8f, 0.83f, 0.88f), Columns[c], Y);
		}
		Y += 26.f;
	}

	// ---- occlusion
	Y += 16.f;
	Text(TEXT("OCCLUSION SETTINGS     nodes: Get FMOD User Property (Bool), Get FMOD User Properties (all at once)"), Dim, 28.f, Y); Y += 28.f;
	const TCHAR* AmbienceKeys[] = { TEXT("[G]"), TEXT("[H]"), TEXT("") };
	for (int32 i = 0; i < Ambiences.Num(); i++)
	{
		const FAmbience& Ambience = Ambiences[i];
		const FLinearColor Color = Ambience.bPlaying ? FLinearColor::White : FLinearColor(0.8f, 0.83f, 0.88f);
		Text(AmbienceKeys[FMath::Min(i, 2)], Accent, 40.f, Y);
		Text(Ambience.Name, Color, 80.f, Y);
		Text(FString::Printf(TEXT("use_occlusion %s"), Ambience.bUseOcclusion ? TEXT("true") : TEXT("false")), Ambience.bUseOcclusion ? Color : Dim, 190.f, Y);
		Text(Ambience.bUseOcclusion ? Ambience.Settings : TEXT("no settings: this event is skipped by the occlusion system"), Ambience.bUseOcclusion ? Color : Dim, 380.f, Y);
		if (Ambience.bPlaying)
		{
			Text(TEXT("playing"), Good, 1150.f, Y);
		}
		Y += 26.f;
	}

	// ---- edge cases
	Y += 16.f;
	if (bShowEdgeCases)
	{
		Text(TEXT("EDGE CASES     what the library returns when something is off"), Dim, 28.f, Y); Y += 28.f;
		for (const FString& Line : EdgeLines)
		{
			TArray<FString> Cells;
			Line.ParseIntoArray(Cells, TEXT("|"));
			Text(Cells[0], FLinearColor(0.8f, 0.83f, 0.88f), 80.f, Y);
			Text(Cells.Num() > 1 ? TEXT("->  ") + Cells[1] : FString(), FLinearColor::White, 400.f, Y);
			Y += 26.f;
		}
	}
	else
	{
		Text(TEXT("Tab - edge cases: wrong letter case, a missing property, the wrong getter type"), Dim, 28.f, Y);
	}

	Text(TEXT("No reaction to the keys? Click inside the viewport once so it gets the keyboard."), Dim, 28.f, 688.f, 1.0f);

	FString ShotPath;
	if (FParse::Value(FCommandLine::Get(), TEXT("-DemoShot="), ShotPath))
	{
		if (!bShotRequested && Now >= ShotAt)
		{
			bShotRequested = true;
			FScreenshotRequest::RequestScreenshot(ShotPath, false, false);
		}
		if (bShotRequested && !bQuitRequested && Now >= ShotAt + 2.0f)
		{
			bQuitRequested = true;
			UKismetSystemLibrary::QuitGame(this, nullptr, EQuitPreference::Quit, false);
		}
	}
}
