# SynNB – N-Back Cognitive Test Platform

SynNB is a web-based cognitive testing platform designed to administer different types of N-Back tests, record participant performance, and provide researchers with access to test session data.

The project provides four test formats, three difficulty levels, and performance measurements such as accuracy and reaction time. It consists of a React frontend and an ASP.NET Core Web API backend.

---

# Table of Contents

1. [Project Overview](#1-project-overview)
2. [For Users](#2-for-users)
   - [What Is the N-Back Test?](#21-what-is-the-n-back-test)
   - [Test Types](#22-test-types)
   - [Difficulty Levels](#23-difficulty-levels)
   - [Test Procedure](#24-test-procedure)
   - [Recorded Measurements](#25-recorded-measurements)
3. [System Architecture](#3-system-architecture)
4. [Technologies](#4-technologies)
5. [Project Directory Structure](#5-project-directory-structure)
6. [Requirements](#6-requirements)
7. [Installation and Setup](#7-installation-and-setup)
8. [Running the Application](#8-running-the-application)
   - [Starting the Backend](#81-starting-the-backend)
   - [Starting the Frontend](#82-starting-the-frontend)
   - [Accessing the Application](#83-accessing-the-application)
9. [Environment Configuration](#9-environment-configuration)
10. [Database Configuration](#10-database-configuration)
11. [Testing and Data Collection](#11-testing-and-data-collection)
12. [Troubleshooting](#12-troubleshooting)
13. [Developer Guidelines](#13-developer-guidelines)

---

# 1. Project Overview

SynNB is a cognitive testing application based on the N-Back paradigm. It allows participants to complete cognitive tasks through an interactive web interface while recording their performance.

The platform supports:

- Standard N-Back testing.
- Spatial N-Back testing.
- Gamified N-Back testing.
- Spatial Gamified N-Back testing.
- Three difficulty levels: 1-Back, 2-Back, and 3-Back.
- Performance tracking and test session recording.
- Reaction time measurements.
- Researcher-oriented access to collected test data.

The application is divided into two main parts:

- **Frontend:** React application responsible for the user interface and test interactions.
- **Backend:** ASP.NET Core Web API responsible for application logic, API communication, and database operations.

# 2. For Users

## 2.1. What Is the N-Back Test?

The N-Back test is a cognitive task used to evaluate working memory and the ability to continuously monitor and update information.

During the test, participants are presented with a sequence of stimuli. They must determine whether the current stimulus matches the stimulus presented N steps earlier.

For example:

- In **1-Back**, the current stimulus is compared with the previous stimulus.
- In **2-Back**, the current stimulus is compared with the stimulus presented two steps earlier.
- In **3-Back**, the current stimulus is compared with the stimulus presented three steps earlier.

The difficulty increases as the value of N increases because participants must retain and compare more information.

## 2.2. Test Types

SynNB includes four different test formats.

### Standard N-Back

Participants are presented with a sequence of stimuli and determine whether the current stimulus matches the one presented N steps earlier.

### Spatial N-Back

Participants observe stimuli appearing in different positions on a spatial interface. They must identify whether the current position matches the position presented N steps earlier.

### Gamified N-Back

The N-Back task is presented with game-like elements to make the testing experience more interactive.

### Spatial Gamified N-Back

This format combines spatial N-Back tasks with gamification elements.

## 2.3. Difficulty Levels

Each test format supports three difficulty levels:

| Level | Description |
|---|---|
| 1-Back | Compare the current stimulus with the previous one. |
| 2-Back | Compare the current stimulus with the stimulus two steps earlier. |
| 3-Back | Compare the current stimulus with the stimulus three steps earlier. |

## 2.4. Test Procedure

A typical test session follows these steps:

1. The participant opens the application.
2. The participant selects an available test format.
3. The participant selects the difficulty level.
4. Instructions are displayed before the test begins.
5. Practice trials may be provided to familiarize the participant with the task.
6. The scored test begins.
7. The participant responds to each stimulus.
8. The application records the test results.
9. The session data can be accessed through the application's available result and researcher interfaces.

Each test contains **20 scored trials**. Practice trials are separate and are not included in the scored trial count.

## 2.5. Recorded Measurements

The application records performance-related information during test sessions.

Depending on the implemented test and session functionality, recorded measurements include:

- **Accuracy:** Whether the participant provides correct responses.
- **Reaction Time:** The time taken to respond, measured in milliseconds.
- **Total Duration:** The overall time spent completing the test.
- **Response Time:** Time-related information associated with participant responses.
- **Average Reaction Time:** The average response time calculated from recorded trials.

These measurements can support the evaluation of working memory performance and response behavior.

---

# 3. System Architecture

SynNB uses a client-server architecture.

### Frontend – React

The frontend provides the user interface and manages interactions with participants.

Its responsibilities include:

- Displaying available test formats and difficulty levels.
- Presenting test instructions and stimuli.
- Collecting participant responses.
- Managing test progression.
- Measuring response times.
- Communicating with the backend API.
- Displaying available results and researcher interfaces.

### Backend – ASP.NET Core Web API

The backend handles server-side application functionality.

Its responsibilities include:

- Receiving frontend API requests.
- Processing application data.
- Managing test session information.
- Communicating with the database.
- Providing data to frontend components through API endpoints.

### Database – PostgreSQL

The database stores application data, including information required for test sessions and performance records.

The project uses PostgreSQL through Supabase.

### Architecture Overview

```text
             PARTICIPANT / RESEARCHER
                       |
                       v
              REACT FRONTEND
                (SynNBReact)
                       |
                       | HTTP Requests
                       v
              ASP.NET CORE API
                (SynNB.Api)
                       |
                       | Entity Framework Core
                       v
                POSTGRESQL
                  (Supabase)
```

---

# 4. Technologies

| Layer | Technology |
|---|---|
| Frontend | React |
| Frontend Build Tool | Vite |
| Frontend Language | JavaScript |
| Backend | ASP.NET Core Web API |
| Backend Language | C# |
| ORM | Entity Framework Core |
| Database | PostgreSQL |
| Database Provider | Npgsql |
| Database Hosting | Supabase |
| API Communication | HTTP / REST |

---

# 5. Project Directory Structure

The project contains two main application folders in the same root directory.

```text
SynNB/
│
├── SynNB.Api/
│   ├── bin/
│   ├── Controllers/
│   ├── Data/
│   ├── Migrations/
│   ├── Models/
│   ├── obj/
│   ├── Properties/
│   │   └── launchSettings.json
│   ├── appsettings.json/
│   ├── Program.cs
│   ├── SynNB.Api.csproj
│   ├── SynNB.Api.http
│   └── WeatherForecast.cs
│
├── SynNBReact/
│   ├── node_modules
│   ├── public/
│   ├── src/
│   │   ├── assets/
│   │   ├── components/
│   │   ├── pages/
│   │   ├── services/
│   │   ├── utils/
│   │   ├── App.css
│   │   ├── App.jsx
│   │   ├── index.css
│   │   └── main.jsx
│   ├── env.
│   ├── .gitignore
│   ├── eslint.config.js
│   ├── index.html
│   ├── package.json/
│   └── vite.config.js
│
└── README.md
```

**Note:** This is a conceptual directory overview. Actual subfolders may differ depending on the current implementation.

---

# 6. Requirements

Install the following tools before running the project:

- **Node.js and npm:** Required for the React frontend.
- **.NET SDK:** Required for the ASP.NET Core backend.
- **PostgreSQL / Supabase access:** Required for database connectivity.
- **Visual Studio Code or Visual Studio:** Recommended for development.
- **Git:** Recommended for version control.

You can verify the installations using:

```powershell
node --version
npm --version
dotnet --version
git --version
```

---

# 7. Installation and Setup

Clone the repository:

```powershell
git clone <REPOSITORY_URL>
```

Navigate to the project directory:

```powershell
cd SynNB
```

The backend and frontend dependencies must be installed separately.

## Backend Setup

Navigate to the backend directory:

```powershell
cd SynNB.Api
```

Restore the .NET dependencies:

```powershell
dotnet restore
```

Build the backend:

```powershell
dotnet build
```

## Frontend Setup

Open a second terminal and navigate to the frontend directory:

```powershell
cd "your_path"
```

Install the frontend dependencies:

```powershell
npm install
```

---

# 8. Running the Application

The backend and frontend must run simultaneously in separate terminals.

## 8.1. Starting the Backend

Open the first terminal and execute:

```powershell
cd "your_path"
dotnet run --urls "http://0.0.0.0:5128"
```

The backend will listen on port **5128**.

Local API address:

```text
http://localhost:5128
```

Network access address:

```text
http://YOUR_IP:5128
```

Replace `YOUR_IP` with the local IPv4 address of the computer running the backend.

To find your IPv4 address, execute:

```powershell
ipconfig
```

Look for the IPv4 Address under the active network adapter.

## 8.2. Starting the Frontend

Open a second terminal and execute:

```powershell
cd "C:\Users\Helin Harman\Desktop\SynNB\SynNBReact"
npm install
npx vite --host 0.0.0.0
```

Vite will start the React development server and display the available addresses in the terminal.

The application can typically be accessed locally through:

```text
http://localhost:5173
```

For access from another device on the same network, use:

```text
http://YOUR_IP:5173
```

Use the exact network address displayed by Vite if it differs.

## 8.3. Accessing the Application

When both services are running:

| Service | Address |
|---|---|
| Frontend | `http://localhost:5173` |
| Backend | `http://localhost:5128` |
| Frontend (network) | `http://YOUR_IP:5173` |
| Backend (network) | `http://YOUR_IP:5128` |

The frontend communicates with the backend using the API address configured in its environment variables.

**Important:** When accessing the frontend from another device, `localhost` refers to that device itself, not the computer running the backend. Therefore, the frontend API URL must point to the backend computer's local IP address.

---

# 9. Environment Configuration

The frontend uses environment variables to configure the backend API address.

Create or update the `.env` file inside `SynNBReact`:

```env
VITE_API_URL=http://YOUR_IP:5128
```

Replace `YOUR_IP` with the IPv4 address of the computer running the backend.

For local-only development, the API address can be:

```env
VITE_API_URL=http://localhost:5128
```

After changing `.env`, restart the Vite development server so the new configuration is loaded.

Do not commit sensitive credentials, database passwords, or private API keys to a public repository.

### Researcher Panel access (backend)

The Researcher Panel API (`/api/researcher/*`) is open to every signed-in SynNB account; anonymous requests are rejected. After login the API returns a token (valid for 8 hours) and the panel sends it with every request. Configure this backend setting (on Railway use the double-underscore name as an environment variable):

| Setting | Railway variable | Value |
|---|---|---|
| `Auth:JwtSecret` | `Auth__JwtSecret` | A random secret of at least 32 characters. If it is missing, the API uses a temporary key and researchers must log in again after every restart. |


---

# 10. Database Configuration

SynNB uses PostgreSQL hosted through Supabase.

The backend requires a valid database connection string.

The connection string should be configured using the application's configuration system, such as `appsettings.json` or environment variables.

Example configuration structure:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "<YOUR_POSTGRESQL_CONNECTION_STRING>"
  }
}
```

The actual connection string must be obtained from the project's Supabase configuration.

### Entity Framework Core

The backend uses Entity Framework Core to communicate with PostgreSQL through the Npgsql provider.

If database migrations are part of the current project setup, they can be applied using:

```powershell
dotnet ef database update
```

If the Entity Framework command-line tool is not installed:

```powershell
dotnet tool install --global dotnet-ef
```

Run migration commands from the backend project directory, and ensure the correct database connection is configured first.

---

# 11. Testing and Data Collection

## Researcher Panel and statistical analyses

The Researcher Panel (`/researcher`) reads completed sessions from the database and shows:

- Overview: participants, completed tests, trials, overall accuracy, mean reaction time and mean test duration, with charts by test type and N-Back level.
- Key findings (Overview and Statistical Analysis): a written summary generated from the current data and filters. It ranks the test types (mean of the three levels, participants with all 12 conditions), names the best one (highest accuracy or fastest reaction time), says whether the difference is statistically significant using the test recommended by the assumption checks, and describes the effect of the N-Back level.
- Participant Results: filterable session table (test type, level, participant, date) with trial-level details.
- Statistical Analysis: descriptive statistics, Wilcoxon signed-rank tests, paired samples t-tests (Cohen's dz), Friedman tests (Kendall's W), one-way repeated measures ANOVA (partial η²) and Bonferroni correction, for accuracy or reaction time.
- Assumptions & Test Choice: warnings about the data (small N, ceiling effects, skewed reaction times), Shapiro-Wilk normality per condition and on paired differences, Mauchly's sphericity test with the Greenhouse-Geisser correction, and the recommended test for each comparison (paired t-test or Wilcoxon; repeated measures ANOVA, its Greenhouse-Geisser correction or Friedman) with the reasons.
- Outliers: univariate flags per condition (z-score |z| > 3.29, iterative Grubbs test at α = .05, box plot 1.5 × IQR) and multivariate flags with the Mahalanobis distance against χ² (p < .001). Flagged values are never removed from the analyses automatically.
- Delays: the estimated delay between an answer and the next stimulus, per condition, session and trial. It is calculated from existing records as `CreatedAtUtc(k) − CreatedAtUtc(k − 1) − ReactionTimeMs(k)`. `CreatedAtUtc` is set on the server, so the value is an estimate that includes network variation; the first scored trial of a session has no value.
- Export: trial-level CSV with the estimated delays, delay summary CSV, filtered sessions CSV, analysis tables CSV (including assumption checks, outliers and Mahalanobis distances), analysis JSON and a printable HTML report.

All calculations run in the API (`SynNB.Api/Services/Statistics` and `Services/Analysis`). Analysis rules:

- Accuracy, correct and error counts are recalculated from `TrialResults`; duplicate trial records with the same trial number are counted once.
- Test type names are normalised to `Standard`, `Spatial`, `Gamified`, `Spatial Gamified`.
- When a participant has more than one completed session in the same condition, the panel uses the first completed session by default (last session or the mean can be selected).
- Paired tests only use participants who completed every compared condition; every table shows its own N.

`SynNB.Tests` checks the statistics against SciPy reference values (`scipy_reference_cases.json`, produced by `generate_reference_cases.py`) and the assumption and outlier methods against SciPy and pingouin (`assumption_reference_cases.json`, produced by `generate_assumption_cases.py`). Run them with:

```powershell
dotnet test SynNB.Tests
```

SynNB is designed to collect cognitive test performance data.

The application supports four test formats and three difficulty levels. Each test contains 20 scored trials, while practice trials are handled separately.

When evaluating test functionality, the following areas should be checked:

- Correct selection of test format.
- Correct selection of difficulty level.
- Correct N-Back stimulus comparison.
- Correct response handling.
- Accurate reaction time measurement.
- Correct trial progression.
- Correct completion of the 20 scored trials.
- Successful session data submission.
- Correct database persistence.
- Correct display of available results.

Researchers should distinguish between practice trials and scored trials when interpreting collected data.

---

# 12. Troubleshooting

### Backend does not start

Check whether the .NET SDK is installed:

```powershell
dotnet --version
```

Restore dependencies and rebuild:

```powershell
dotnet restore
dotnet build
```

Also check whether port `5128` is already being used by another process.

### Frontend does not start

Check Node.js and npm:

```powershell
node --version
npm --version
```

Reinstall dependencies if necessary:

```powershell
npm install
```

Then start Vite:

```powershell
npx vite --host 0.0.0.0
```

### Frontend cannot connect to the backend

Check the following:

1. Confirm that the backend is running.
2. Confirm that the backend address in `.env` is correct.
3. Confirm that the backend is listening on port `5128`.
4. Restart Vite after modifying `.env`.
5. Check the backend CORS configuration.
6. If accessing from another device, use the backend computer's local IP address instead of `localhost`.

### CORS errors

The backend must allow requests from the frontend's origin.

For local development, the frontend origin is usually:

```text
http://localhost:5173
```

For network access, it may be:

```text
http://YOUR_IP:5173
```

Ensure that the backend CORS policy permits the actual frontend origin being used.

### Database connection errors

Check:

- Supabase availability.
- PostgreSQL connection string.
- Database credentials.
- Network connectivity.
- Entity Framework Core configuration.
- Whether the required migrations have been applied.

### Other devices cannot access the application

If the application is being accessed from another device on the same network:

- Start the backend with `http://0.0.0.0:5128`.
- Start Vite with `--host 0.0.0.0`.
- Use the host computer's local IPv4 address.
- Check Windows Firewall rules for the required ports.
- Ensure both devices are connected to the same network.

---

# 13. Developer Guidelines

When developing or maintaining SynNB, consider the following principles:

### Frontend Development

- Keep UI components organized and reusable.
- Separate API communication from presentation components.
- Maintain consistent test behavior across all formats.
- Ensure that reaction time measurements are handled consistently.
- Test both local and network access when modifying API configuration.

### Backend Development

- Keep controllers focused on handling HTTP requests.
- Separate business logic from API controllers where appropriate.
- Use Entity Framework Core for database operations.
- Validate incoming data before processing it.
- Handle database and API errors appropriately.

### Database Development

- Keep entity and database configurations consistent.
- Use migrations when changing the database schema.
- Avoid committing database credentials.
- Verify that session and trial data are persisted correctly.

### General Development

- Test changes before committing them.
- Avoid modifying unrelated test behavior.
- Keep frontend and backend configuration synchronized.
- Use meaningful Git commit messages.
- Update this README when installation or execution procedures change.

---

# Quick Start

To run the complete SynNB application, open two separate terminals.

**Terminal 1 – Backend**

```powershell
cd "your_path"
dotnet run --urls "http://0.0.0.0:5128"
```

**Terminal 2 – Frontend**

```powershell
cd "your_path"
npx vite --host 0.0.0.0
```

Open the frontend address displayed by Vite, usually:

```text
http://localhost:5173
```

Make sure the backend is running and the frontend API URL is configured correctly before starting a test session.

---

**SynNB – N-Back Cognitive Test Platform**  
*Developed for cognitive testing, performance measurement, and research purposes.*