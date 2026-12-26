@echo off
rem ---------------------------------------------------------------------------------------------
rem  Makes the demo video's voice-over files (demo\audio\<Cut>-<scene>.wav) with Google
rem  Text-to-Speech, using the API key stored in C:\keys\gemini-tts.txt. No login needed.
rem
rem    make-voice.bat                 makes only the files that are missing (normal use)
rem    make-voice.bat Walkthrough     the same, named cut (Walkthrough is the only cut now)
rem    make-voice.bat redo            deletes EVERY wav first, then makes them all again
rem
rem  Then:  npm run render   (in this folder) builds the videos from the clips and the wavs.
rem  Voice: an API key can only use Google's "Chirp 3 HD" voice named Kore (audio\_FALLBACK_CHIRP3.txt
rem  says so). The Gemini voice needs a gcloud login instead: run: gcloud auth login, then node scripts\tts.mjs with no key set (the first lines of scripts\tts.mjs explain it).
rem  Needs Node 22. The key is read into this window only; it is never printed or saved.
rem ---------------------------------------------------------------------------------------------
setlocal
cd /d "%~dp0"

set "KEYFILE=C:\keys\gemini-tts.txt"
if not exist "%KEYFILE%" (
  echo Cannot find %KEYFILE%. Put the Google API key on the first line of that file.
  exit /b 1
)
set "GOOGLE_TTS_API_KEY="
set /p GOOGLE_TTS_API_KEY=<"%KEYFILE%"
if not defined GOOGLE_TTS_API_KEY (
  echo %KEYFILE% is empty.
  exit /b 1
)

where node >nul 2>nul || (echo Node is not on PATH. Install Node 22 and open a new window. & exit /b 1)
if not exist node_modules (
  echo First run: installing the demo's packages...
  call npm install || exit /b 1
)

if /i "%~1"=="redo" (
  echo Deleting every existing wav in audio\ ...
  del /q audio\*.wav 2>nul
  shift
)

echo.
echo Words-per-second check (fix any line marked TOO FAST in voiceover.json, then run this again):
node scripts\tts.mjs --ssml-only | findstr /i "TOO"
echo.

echo Making the voice files that do not exist yet...
node scripts\tts.mjs %1 %2 %3 %4 %5
if errorlevel 1 (
  echo.
  echo The voice step failed. A 403 means the key is wrong or Text-to-Speech is not enabled for its project.
  exit /b 1
)

echo.
echo Done. Files are in %~dp0audio. Next:  npm run render
endlocal
