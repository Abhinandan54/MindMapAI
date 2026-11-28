@echo off
echo Starting MindMapAI Web Application...
start http://localhost:5215
dotnet run --project MindMapAI --launch-profile http
pause
