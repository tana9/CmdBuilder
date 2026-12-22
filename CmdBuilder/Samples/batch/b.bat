@echo off
echo b %*
ping -n 4 127.0.0.1 >nul
exit /b 0
