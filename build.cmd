@echo off
rem Chay test roi tao PinyinTelex.exe (can .NET SDK)
cd /d "%~dp0"
dotnet build tests -c Release -o "%TEMP%\PinyinTelexTests" -v q || goto loi
"%TEMP%\PinyinTelexTests\Tests.exe" tests\pinyin_cases.txt tests\telex_golden.txt src\Instruction.md || goto loi
dotnet build src -c Release -o "%TEMP%\PinyinTelexBuild" -v q || goto loi
copy /y "%TEMP%\PinyinTelexBuild\PinyinTelex.exe" . || goto loi
exit /b 0

:loi
echo.
echo BUILD LOI, chua tao PinyinTelex.exe moi. Xem dong bao loi o tren.
if not defined CI pause
exit /b 1
