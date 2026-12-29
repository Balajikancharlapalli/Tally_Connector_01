# FSS Tally Connector – Development Setup

## Prerequisites
- **.NET 10 SDK** (for building `FSS-Tally-Connector.sln`, WPF Desktop, and Worker Service)
- **Node.js 20+ / 26+** and **npm** (for `src/Cloud/FSS.Connector.API`)
- **MySQL 8.0+** or **MariaDB 10.6+**
- **Inno Setup 6** (for building `FSS_Tally_Connector_Setup.exe`)

## Running the Cloud API
```powershell
cd src\Cloud\FSS.Connector.API
copy .env.example .env
npm install
npm start
```

## Running the .NET Solution
```powershell
dotnet restore FSS-Tally-Connector.sln
dotnet build FSS-Tally-Connector.sln
dotnet test FSS-Tally-Connector.sln
```
