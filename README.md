# Self-identifying the mental health status and get guidance for support

> **Project Description:**  
> Many individuals struggle to identify mental health issues on their own, leading to delayed intervention. This project aims to develop a self-assessment tool that allows individuals to evaluate their mental health status and receive personalized guidance and support resources for better well-being.

---

## 🌟 Overview & System Highlights

**MindMapAI** is an AI-powered mental wellness web application built with **C#** and **ASP.NET Core (.NET 10)**, featuring a **Two-Phase Adaptive Self-Assessment**, an **Interactive Concept Mind Map**, **Role-Based Support (`User`, `Counselor`, `Admin`)**, and **Google Gemini AI**.

### Core Modules

1. **Two-Phase Adaptive Clinical Self-Assessment**:
   - **Phase 1: Baseline Screening (26 Questions)**:
     - **PHQ-9 (Depression)**: 9 items scored with standardized clinical cutoffs (*0–4 Minimal, 5–9 Mild, 10–14 Moderate, 15–19 Moderately Severe, 20–27 Severe*), including a safety-critical checkpoint that surfaces immediate crisis support if endorsed.
     - **GAD-7 (Anxiety)**: 7 items scored with standardized clinical cutoffs (*0–4 Minimal, 5–9 Mild, 10–14 Moderate, 15–21 Severe*).
     - **PSS-10 (Perceived Stress)**: 10 items evaluating perceived uncontrollability, overload, and reverse-scored coping resilience (adapted to a unified `0–3` frequency scale).
   - **Phase 2: AI-Synthesized Personalized Deep-Dive**:
     - Analyzes Phase 1 responses (accounting for reverse-scored items) and prompts Google Gemini to generate tailored follow-up categories and questions probing elevated areas, with a weighted deterministic fallback (`GeneratePhase2Fallback`) when offline.
   - **Targeted Coping & Printable Summary**:
     - Prioritizes coping strategies based on both overall severity and highest-distress categories, and includes a **Print / Save PDF Summary** view.

2. **Interactive Wellbeing Concept Mind Map**:
   - **Left Side:** *Self-Identified Indicators* (domain scores, percentages, and severity colors).
   - **Center Node:** *Evaluated Mental Health Status Profile* + personalized AI insight.
   - **Right Side:** *Personalized Guidance* (domain-matched coping strategies) and *Support & Intervention* (24/7 helplines, highlighted when safety flags trigger).
   - Features smooth SVG Bézier connectors, pan/zoom controls, auto-fit scaling, scrollable node detail modals, and a pre-assessment *Holistic Wellness Framework* preview.

3. **Assessment-Aware Google Gemini AI Companion**:
   - **Streaming Chat (SSE) + Fallback:** Real-time Server-Sent Events streaming (`POST /Chat/Stream`) with automatic fallback to `POST /Chat/Send`.
   - **Full Assessment Context Toggle:** Signed-in users can opt in to share their latest assessment breakdown and trend with the companion for detailed, structured explanations and coping plans.
   - **Crisis & Safety Guardrails:** Immediate keyword interception displaying **Tele-MANAS (14416)**, **iCall (9152987821)**, **AASRA (9820466627)**, and **112**.

4. **Longitudinal History & Trend Tracking**:
   - Private, user-isolated assessment history stored locally in `%LOCALAPPDATA%\MindMapAI\history.json`.
   - Inline SVG longitudinal distress trend chart, AI-generated progress analysis across sessions, collapsible Phase 2 breakdown, and Print/PDF export.

5. **Role-Based Access & Consent-First Support**:
   - **`User`**: Registers publicly with instant access; takes assessments, tracks private history, chats with AI, and can optionally share an assessment summary with explicit consent to request counselor guidance.
   - **`Counselor`**: Can request registration publicly (locked until Admin approval) or be created directly by Admin; views **only** consented user referrals and replies with guidance notes.
   - **`Admin`**: Views **anonymized aggregate analytics** (never raw answers or private chat logs), manages Support Resources/Helplines dynamically, approves/rejects Counselor sign-ups, and manages user roles/activation.

6. **Support & Helplines Directory**:
   - Dynamic helpline directory managed by Admin with clickable `tel:` phone links and external resources (**Tele-MANAS**, **iCall**, **AASRA**, **Vandrevala Foundation**, **988**, **Samaritans**, **Find A Helpline**).

---

## 🛠️ Technology Stack

- **Backend**: C#, ASP.NET Core MVC (.NET 10), Cookie Authentication, PBKDF2-SHA256 Password Hashing, Server-Sent Events (SSE), Antiforgery Protection.
- **AI Engine**: Google Gemini REST API (`gemini-flash-lite-latest`) with rule-based fallbacks.
- **Frontend**: Razor Views, Semantic HTML5, CSS3 Custom Properties (zero external CSS frameworks), Vanilla ES6+ JavaScript.
- **Visualization**: Custom Interactive SVG Mind Map (`mindmap-visualizer.js`) & SVG Longitudinal Trend Chart.
- **Data Persistence**: Device-local JSON persistence under `%LOCALAPPDATA%\MindMapAI\` (`history.json`, `users.json`, `resources.json`, `referrals.json`).
- **Testing**: xUnit (`MindMapAI.Tests`) covering scoring cutoffs, reverse scoring, safety triggers, domain coping prioritization, crisis chat interception, auth/role approval, user history isolation, and referrals.

---

## 🚀 How to Run the Website

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download) installed.
- *(Optional for live Gemini AI)* Set your Google Gemini API key via User Secrets instead of committing it to `appsettings.json`:
  ```powershell
  dotnet user-secrets --project MindMapAI set "AI:ApiKey" "YOUR_GEMINI_API_KEY"
  ```

### Option 1: Visual Studio (Recommended)
1. Open [MindMapAI.sln](MindMapAI.sln) in Visual Studio.
2. Right-click **`MindMapAI`** in Solution Explorer → **Set as Startup Project**.
3. Select the **`http`** or **`https`** profile and press **`F5`**.
4. Open **Test → Test Explorer** → **Run All Tests** to execute `MindMapAI.Tests`.

### Option 2: 1-Click Launch (Windows)
Double-click `run-web.bat` to start the server and open `http://localhost:5215`.

### Option 3: Command Line (CLI)
```powershell
dotnet test
dotnet run --project MindMapAI --launch-profile http
```
Then visit [http://localhost:5215](http://localhost:5215).

---

## 🎓 Demo Accounts (Built-In for Testing)
On the **Log In** page, quick-fill buttons are available for testing all three roles:
- **User:** `student@mindmapai.local` / `Student@123`
- **Counselor:** `counselor@mindmapai.local` / `Counselor@123`
- **Admin:** `admin@mindmapai.local` / `Admin@123`

---

## 🔒 Privacy & Medical Disclaimer
MindMapAI is an academic self-reflection and early-intervention screening project — **not** a substitute for clinical diagnosis or professional medical care. Assessment data is stored locally on the host machine, Admin analytics are strictly anonymized, and Counselor sharing requires explicit user consent. If you are in crisis, please call **112**, **Tele-MANAS (14416)**, or **AASRA (9820466627)** immediately.
