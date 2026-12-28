<div align="center">

# 🎓 Campus Project & Thesis Management System

**One place for BRACU CSE projects and theses, from making a team to the final defense.**

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-ASP.NET_Core_MVC-239120?style=for-the-badge)
![SQLite](https://img.shields.io/badge/SQLite-EF_Core_8-003B57?style=for-the-badge&logo=sqlite&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5.3-7952B3?style=for-the-badge&logo=bootstrap&logoColor=white)

![Course](https://img.shields.io/badge/Course-CSE470_Section_13-0b5ed7)
![Features](https://img.shields.io/badge/Features-12_done-success)
![Tests](https://img.shields.io/badge/Checks-485_passed-success)

[Features](#-features) • [How it works](#-how-it-works) • [Run it](#-run-it) • [Demo accounts](#-demo-accounts) • [Documents](#-documents)

</div>

---

## 📖 About

Students, supervisors and the department coordinator all work on the same project, but often through emails and paper. CPTMS puts that work in one web app:

- 👨‍🎓 **Students** make a team, choose supervisors, write a proposal and follow their milestones.
- 👩‍🏫 **Supervisors** post topics, review proposals and check the progress of their teams.
- 🏛️ **The coordinator** sets the rules, approves teams, assigns supervisors and gives the final decision on proposals.

Each person sees their own dashboard with the next thing to do.

## 👥 Team

| Name | Student ID | GitHub | Features |
| :--- | :--- | :--- | :--- |
| **Walid Mahmood** | 22201456 | [@WalidMahmood](https://github.com/WalidMahmood) | F1, F5, F7, F8, F9, F10 |
| **Sabab Al Saba** | 24101529 | [@Sabab90](https://github.com/Sabab90) | F2, F3, F4, F12, F14, F16 |

**Course:** CSE470 Software Engineering, Section 13<br>
**Faculty:** Mr. Soumya Swagata Biswas [SOSB] ([@soumya-swagata](https://github.com/soumya-swagata))

## ✨ Features

### 🤝 Teams and rules

| ID | Feature | What it does |
| :---: | :--- | :--- |
| **F1** | Team formation | Create a team, invite members, ask to join, change the leader and get the team approved. A student can be in only one team. |
| **F5** | Eligibility rules | Checks CGPA, credits, semester, department and team size. The coordinator can edit the rules. |

### 🔎 Topics and supervisors

| ID | Feature | What it does |
| :---: | :--- | :--- |
| **F2** | Topic discovery | Supervisors post topics. Everyone can search and filter by domain, skill, type and free slots. |
| **F3** | Faculty capacity | Shows each supervisor's interests and free slots. Nobody can go above the coordinator's limit. |
| **F4** | Supervisor assignment | A team ranks up to three supervisors, and the coordinator assigns one with a free slot. |

### 📝 Proposals

| ID | Feature | What it does |
| :---: | :--- | :--- |
| **F7** | Proposal submission | Write a proposal, save it as a draft and submit it. Submitted text cannot be edited. |
| **F8** | Two-step review | The supervisor decides first, then the department. Every decision is saved. |
| **F9** | Revision | A reviewer marks the sections to change, and the team sends a new version with an answer. |
| **F10** | Version history | Every version is kept, and two versions can be compared side by side. |

### 📈 Project work

| ID | Feature | What it does |
| :---: | :--- | :--- |
| **F12** | Milestones | Creates Pre-Thesis 1, Pre-Thesis 2 and Final Defense after approval. Teams can add their own milestones. |
| **F14** | Progress and blockers | Shows completed, overdue and blocked work. Teams can report a problem to their supervisor. |
| **F16** | Notifications | Tells people about decisions, assignments and deadlines inside the app. |

## 🔄 How it works

```mermaid
flowchart LR
    A[Make a team] --> B[Coordinator approves]
    B --> C[Supervisor assigned]
    C --> D[Write proposal]
    D --> E{Supervisor decides}
    E -->|Approve| F{Department decides}
    E -->|Ask for changes| D
    F -->|Ask for changes| D
    F -->|Approve| G[Pre-Thesis 1]
    G --> H[Pre-Thesis 2]
    H --> I[Final Defense]
```

A new version always goes back to the supervisor first. A reviewer can also reject a proposal, and the team can then write a new one.

### 📏 Default rules

These follow the BRACU CSE thesis policy. The coordinator can change them in the app.

| | Thesis | Project |
| :--- | :---: | :---: |
| Minimum CGPA | 3.00 | 2.00 |
| Minimum credits | 75 | 75 |
| Team size | 1 to 5 | 1 to 5 |

## 🛠️ Built with

| Part | Technology |
| :--- | :--- |
| Backend | ASP.NET Core 8 MVC (C#) |
| Database | SQLite with Entity Framework Core 8 |
| Login and roles | ASP.NET Core Identity |
| Pages | Razor views, Bootstrap 5.3, Bootstrap Icons |

## 🚀 Run it

**You need:** the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and an internet connection.

**1. Get the code**

```bash
git clone https://github.com/WalidMahmood/Campus-Project-Thesis-Management-System-CPTMS-.git
cd Campus-Project-Thesis-Management-System-CPTMS-
```

**2. Start the app**

```bash
dotnet run
```

**3. Open it**

Go to the address shown in the terminal, usually `http://localhost:5000`.

> [!NOTE]
> The database and demo accounts are created on the first run. If you have a `cptms.db` file from an older version, delete it first.

## 🔑 Demo accounts

| Role | Email | Password |
| :--- | :--- | :--- |
| 🏛️ Coordinator | `coordinator@cptms.edu` | `Admin@123456` |
| 👩‍🏫 Supervisor | `supervisor@cptms.edu` | `Supervisor@123456` |
| 👩‍🏫 Supervisor | `supervisor2@cptms.edu` | `Supervisor@123456` |
| 👨‍🎓 Student | `student@cptms.edu` | `Student@123456` |
| 👨‍🎓 Student | `student2@cptms.edu` | `Student@123456` |
| 👨‍🎓 Student | `student3@cptms.edu` | `Student@123456` |
| 🚫 Student who does not meet the rules | `ineligible@cptms.edu` | `Student@123456` |

## 📁 Folder structure

The project follows the Model-View-Controller (MVC) pattern.

```
CPTMS/
├── Controllers/       Handle requests and check who is allowed
├── Models/
│   ├── Entities/      Database tables
│   └── ViewModels/    Data for each page and form
├── Views/             Razor pages, one folder per controller
├── Services/          Rules and saving
├── ViewComponents/    The notification bell
├── Data/              Database setup, demo data and the BRACU faculty list
├── wwwroot/           CSS and JavaScript
├── docs/              SRS
└── Program.cs         Startup and settings
```

<details>
<summary><b>Where is the code for each feature?</b></summary>

| ID | Controller | Service |
| :---: | :--- | :--- |
| F1 | `TeamsController` | `EligibilityService` |
| F2 | `TopicsController` | |
| F3 | `FacultyController` | |
| F4 | `AssignmentsController` | `AssignmentService` |
| F5 | `EligibilityController` | `EligibilityService` |
| F7 | `ProposalsController` | `ProposalService` |
| F8 | `ProposalReviewsController` | `ProposalReviewService` |
| F9 | `ProposalReviewsController`, `ProposalsController` | `ProposalReviewService`, `ProposalService` |
| F10 | `ProposalsController` | `ProposalService` |
| F12 | `MilestonesController` | `MilestoneService` |
| F14 | `ProgressController` | `ProgressService` |
| F16 | `NotificationsController` | `NotificationService`, `ReminderService` |

</details>

## ✅ Testing

All 12 features were tested with 485 automated checks, including wrong input, access control and double clicks. Testing found 19 bugs, and all of them are fixed. The [QA test report](QA_Test_Report.pdf) has the test cases, bugs and known limits.

## 📄 Documents

| Document | About |
| :--- | :--- |
| 📘 [SRS](docs/CPTMS_SRS_Draft.pdf) | Requirements, design and scope |
| 🧪 [QA test report](QA_Test_Report.pdf) | Test cases, bugs and load test |
| 👥 [Contribution sheet](CPTMS_Contribution_Sheet.xlsx) | Who built which feature |
