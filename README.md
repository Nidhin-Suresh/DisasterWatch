# DisasterWatch – Live Disaster Alert System

A real-time disaster monitoring and alert platform designed to help users stay informed about natural disasters such as floods, cyclones, heavy rainfall, earthquakes and wildfires.

## Project Overview

DisasterWatch aims to collect disaster information from external data sources, identify events that may affect users' saved locations, and deliver timely alerts through a web application.

## Technology Stack

### Backend
- ASP.NET Core Web API (.NET 10)
- C#
- Entity Framework Core
- SQLite

### Frontend
- Angular (planned)

### Real-time Communication
- SignalR (planned)

### Maps
- Leaflet and OpenStreetMap (planned)

## Current Features

- Disaster event management API
- Create, retrieve, update and delete disaster events (CRUD)
- SQLite database integration
- Entity Framework Core migrations

## Project Structure

```text
DisasterWatch/
├── DisasterWatch.Api/
│   ├── Controllers/
│   ├── Data/
│   ├── Migrations/
│   ├── Models/
│   ├── Services/
│   └── Program.cs
├── .gitignore
└── README.md
```

## Getting Started

### Prerequisites

- .NET 10 SDK
- Visual Studio Code or Visual Studio
- Git

### Run the Backend

1. Clone the repository:

```bash
git clone https://github.com/Nidhin-Suresh/DisasterWatch.git
```

2. Navigate to the project directory:

```bash
cd DisasterWatch
```

3. Restore dependencies:

```bash
dotnet restore .\DisasterWatch.Api
```

4. Apply database migrations:

```bash
dotnet ef database update --project .\DisasterWatch.Api
```

5. Start the API:

```bash
dotnet run --project .\DisasterWatch.Api
```

The API will run at the local URL displayed in your terminal.

## Project Status

Currently under development. Backend CRUD operations and SQLite integration are complete. External disaster data integration, user management, location-based alerts and the Angular frontend are planned.

## License

To be decided.