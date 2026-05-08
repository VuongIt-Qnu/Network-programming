@echo off
chcp 65001 >nul
echo =====================================================
echo     DORM MIDNIGHT SOS - HỆ THỐNG CỨU TRỢ KTX ĐÊM
echo =====================================================
echo.

echo [1] Đang khởi động SERVER (Quản lý Ký túc xá)...
start "SERVER - Quản lý" cmd /k "cd src\DormMidnightSOS.Server && dotnet run"

echo.
timeout /t 4 >nul

echo [2] Đang khởi động CLIENT (Sinh viên)...
start "CLIENT - Sinh viên" cmd /k "cd src\DormMidnightSOS.Client && dotnet run"

echo.
echo Hệ thống đã khởi động!
echo - Server: Quản lý ký túc xá
echo - Client: Sinh viên (có thể mở nhiều cửa sổ)
echo.
pause