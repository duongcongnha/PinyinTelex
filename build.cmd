@echo off
rem Chay test roi tao PinyinTelex.exe (can .NET SDK)
cd /d "%~dp0"
dotnet build tests -c Release -o "%TEMP%\PinyinTelexTests" -v q || exit /b 1
"%TEMP%\PinyinTelexTests\Tests.exe" tests\pinyin_cases.txt tests\telex_golden.txt src\Instruction.md || exit /b 1
dotnet build src -c Release -o "%TEMP%\PinyinTelexBuild" -v q || exit /b 1
copy /y "%TEMP%\PinyinTelexBuild\PinyinTelex.exe" . 
