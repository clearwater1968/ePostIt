@echo off
rem Stands in for claude when run-agent.tests.cs runs run-agent.cs. It saves
rem the arguments and the prompt it was given, prints a recorded stream, and
rem exits with the code the test asks for.
echo %*> "%FAKE_CLAUDE_ARGS%"
findstr "^" > "%FAKE_CLAUDE_PROMPT%"
if defined FAKE_CLAUDE_STREAM type "%FAKE_CLAUDE_STREAM%"
if not defined FAKE_CLAUDE_EXIT set FAKE_CLAUDE_EXIT=0
exit /b %FAKE_CLAUDE_EXIT%
