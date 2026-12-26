# SmartFarm — Smart Garden Management System

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat&logo=dotnet)](https://dotnet.microsoft.com/)
[![WinForms](https://img.shields.io/badge/UI-WinForms-9B4DCA?style=flat)](https://learn.microsoft.com/dotnet/desktop/winforms/)
[![Database](https://img.shields.io/badge/Supabase-PostgreSQL-0B6B7A?style=flat&logo=supabase&logoColor=white)](https://supabase.com/)
[![Architecture](https://img.shields.io/badge/Architecture-3--Layer%20%2B%20API-009688?style=flat)](#project-structure)
[![Arduino](https://img.shields.io/badge/Arduino-Uno%20R3-00979D?style=flat&logo=arduino&logoColor=white)](https://www.arduino.cc/)

---

## Application Overview

Smart Garden Management System is a desktop application designed for managing and operating smart gardens and farms on the .NET Windows Forms platform. The system supports greenhouse management, plant categories, planting seasons and growth logs, task assignment, personnel management, sensor/IoT data, alerts, cost–yield–harvest statistics, and an AI assistant.

The application digitizes operational workflows instead of relying on manual notebooks or disconnected spreadsheets. By centralizing data and daily operations, it enables farm owners to monitor growing areas, detect anomalies early, coordinate staff and tasks efficiently, and generate data-driven reports for decision-making. IoT/Arduino components handle environmental data collection and monitoring, while API, weather, and AI services provide additional advisory and operational support.

---

## Workflow

* **Task Assignment & Backlog (Jira):** [Open Jira Backlog](https://st-team-ixp8qec5.atlassian.net/jira/software/projects/KOUT1234/boards/2/backlog)
* **Bug Tracking & Error Logs (Notion):** [Open Notion Bug List](https://app.notion.com/p/Danh-s-ch-L-i-Bugs-401dedf20bb18090b655e95730fbfd52)
* **Internal Documentation:** [UI Guideline](docs/UI-GUIDELINE.md) · [Auth Changelog](docs/CHANGELOG-AUTH.md) · [UI README](docs/README-UI.md)

---

## Team Members

* Hoàng Minh Hiếu
* Huỳnh Thiên Bảo
* Nguyễn Tuấn Kiệt
* Đoàn Nguyễn Anh Khoa

---

## Project Structure

* `src/SmartFarm` — C# WinForms (.NET 10) desktop application
* `SmartFarm.API` — Backend API (AI, weather, and data integration)
* `Arduino/SmartGreenhouse` — Firmware for IoT sensors and device control
* `tools/HashPassword` — Password hashing utility
* `docs` — Guides, UI documentation, and changelogs
* `SmartFarm.sln` — Main solution file

---

## Issue Reporting & Development Workflow

1. When encountering issues while running WinForms, the API, or Supabase/SMTP connections, log clear reproduction steps, error logs, and the affected branch (`develop` / `main`) in the **Notion Bug List**.
2. Reference the corresponding **Jira** ticket ID in your commits or Pull Requests before merging from `develop` into `main`.
3. Do not commit the `publish/` directory or binary files that exceed GitHub's file size limit (already excluded via `.gitignore`).
