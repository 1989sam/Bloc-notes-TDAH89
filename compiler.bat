@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /win32icon:icone.ico /out:"Bloc-notes-TDAH-89.exe" /r:System.Web.Extensions.dll BlocNotes.cs
pause
