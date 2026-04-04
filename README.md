# Card Game

A full-stack card game built with a .NET 8 API backend, React frontend, and PostgreSQL database.

## Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- [Node.js](https://nodejs.org/) (includes npm)

## Getting Started

### 1. Start the database

```bash
docker compose up -d
```

This starts a PostgreSQL 16 instance on `localhost:5432`.

### 2. Run the backend

```bash
cd backend/CardGame.API
dotnet run
```

### 3. Run the frontend

In a separate terminal:

```bash
cd frontend
npm install
npm run dev
```

The frontend will be available at `http://localhost:3000`.
