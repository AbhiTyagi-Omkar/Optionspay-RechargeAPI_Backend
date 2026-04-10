# 🚀 Recharge & Bill Payment Platform — Backend API
## Complete Setup & Deployment Guide

---

## 📁 Project Structure

```
RechargeAPI/
├── src/
│   ├── API/
│   │   ├── Controllers/
│   │   │   ├── AuthController.cs          ← OTP login, register, social login
│   │   │   ├── RechargeController.cs      ← Recharge, bill pay, wallet
│   │   │   ├── AdminController.cs         ← Full admin panel APIs
│   │   │   └── ReportController.cs        ← All reports + CSV export
│   │   └── Middleware/
│   │       └── GlobalExceptionMiddleware.cs
│   ├── Application/
│   │   ├── DTOs/DTOs.cs                   ← All request/response models
│   │   └── Services/
│   │       ├── AuthService.cs             ← JWT, OTP, social login
│   │       ├── RechargeService.cs         ← Core recharge logic
│   │       ├── WalletService.cs           ← Balance, fund requests
│   │       ├── CommissionService.cs       ← Commission calculation
│   │       ├── APIRouterService.cs        ← API switching logic
│   │       ├── NotificationService.cs     ← SMS, Email, WhatsApp
│   │       └── DashboardService.cs        ← Analytics
│   ├── Domain/
│   │   ├── Entities/Entities.cs           ← All 35+ database entities
│   │   └── Enums/Enums.cs                 ← All enumerations
│   ├── Infrastructure/
│   │   └── Persistence/AppDbContext.cs    ← EF Core DbContext + seed data
│   ├── Program.cs                         ← App startup + DI registration
│   ├── appsettings.json                   ← Development config
│   └── appsettings.Production.json        ← Production config
├── Dockerfile                             ← Container build
├── docker-compose.yml                     ← Full local stack
├── nginx.conf                             ← Production web server
└── README.md
```

---

## ⚙️ STEP 1 — Install Prerequisites

### On Windows (Developer Machine)
```powershell
# 1. Install .NET 8 SDK
# Download from: https://dotnet.microsoft.com/download/dotnet/8

# 2. Install PostgreSQL
# Download from: https://www.postgresql.org/download/windows/
# OR use Docker (recommended)

# 3. Install Docker Desktop
# Download from: https://www.docker.com/products/docker-desktop/

# 4. Install Git
# Download from: https://git-scm.com/

# 5. Install VS Code or Visual Studio 2022
# VS Code: https://code.visualstudio.com/
# Visual Studio: https://visualstudio.microsoft.com/
```

### On Ubuntu/Linux (Server)
```bash
# .NET 8 SDK
wget https://packages.microsoft.com/config/ubuntu/22.04/packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0

# PostgreSQL
sudo apt-get install -y postgresql postgresql-contrib

# Docker
curl -fsSL https://get.docker.com | sh
sudo usermod -aG docker $USER
```

---

## ⚙️ STEP 2 — Database Setup

### Option A: Use Docker (Easiest - Recommended)
```bash
# From project root — starts PostgreSQL + Redis + PgAdmin
docker-compose up postgres redis pgadmin -d

# PostgreSQL will be at: localhost:5432
# PgAdmin will be at:    http://localhost:5050
# PgAdmin login: admin@rechargeapp.com / admin123
```

### Option B: Local PostgreSQL
```sql
-- Run in psql or PgAdmin
CREATE DATABASE "RechargeDB";
CREATE USER rechargeuser WITH PASSWORD 'YourPassword123';
GRANT ALL PRIVILEGES ON DATABASE "RechargeDB" TO rechargeuser;
```

---

## ⚙️ STEP 3 — Configure Connection String

Edit `src/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=RechargeDB;Username=postgres;Password=YourPassword123;"
  },
  "Jwt": {
    "Key": "CHANGE_THIS_TO_A_RANDOM_64_CHARACTER_STRING"
  }
}
```

---

## ⚙️ STEP 4 — Run Database Migrations

```bash
cd RechargeAPI/src

# Install EF Core tools (once)
dotnet tool install --global dotnet-ef

# Create first migration
dotnet ef migrations add InitialCreate --output-dir Infrastructure/Persistence/Migrations

# Apply migration (creates all tables)
dotnet ef database update
```

**This automatically creates ALL tables and seeds:**
- Service categories (Prepaid, Postpaid, DTH, Electricity, Gas, Water, Insurance, Loan)
- 18 telecom circles (Delhi, Mumbai, Karnataka, etc.)
- 10 default operators (Jio, Airtel, Vi, BSNL, Tata Play, Dish TV...)
- Admin roles (Super Admin, Manager, Support)

---

## ⚙️ STEP 5 — Run the API

```bash
cd RechargeAPI/src

# Restore packages
dotnet restore

# Run in development mode
dotnet run

# API will start at: http://localhost:5000
# Swagger docs at:   http://localhost:5000/swagger
```

---

## ⚙️ STEP 6 — Test the API

Open **http://localhost:5000/swagger** in your browser.

### First API calls to test:
```
1. POST /api/v1/auth/send-otp     → { "mobileNo": "9876543210", "purpose": "Register" }
2. POST /api/v1/auth/register     → { "fullName": "Test User", "mobileNo": "9876543210", "otpCode": "123456" }
3. GET  /api/v1/recharge/categories  → Returns all service categories
4. GET  /api/v1/recharge/operators   → Returns all operators
```

---

## 🌐 STEP 7 — Production Deployment (DigitalOcean)

### Server Setup
```bash
# Create a DigitalOcean Droplet: Ubuntu 22.04, 4GB RAM, 2 CPU (~$24/month)
# SSH into server:
ssh root@YOUR_SERVER_IP

# Install dependencies
sudo apt update && sudo apt upgrade -y
sudo apt install -y nginx certbot python3-certbot-nginx

# Install .NET 8
wget https://packages.microsoft.com/config/ubuntu/22.04/packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
sudo apt install -y dotnet-sdk-8.0

# Install Docker
curl -fsSL https://get.docker.com | sh

# Start full stack with Docker
git clone https://github.com/yourusername/rechargeapi.git
cd rechargeapi

# Set production passwords in docker-compose
docker-compose up -d

# SSL Certificate (free via Let's Encrypt)
sudo certbot --nginx -d api.yourdomain.com -d yourdomain.com -d admin.yourdomain.com

# Copy nginx config
sudo cp nginx.conf /etc/nginx/sites-available/rechargeapp
sudo ln -s /etc/nginx/sites-available/rechargeapp /etc/nginx/sites-enabled/
sudo nginx -t && sudo systemctl reload nginx
```

---

## 🔑 KEY API ENDPOINTS SUMMARY

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | /api/v1/auth/send-otp | Send OTP |
| POST | /api/v1/auth/register | Register user |
| POST | /api/v1/auth/login | OTP login |
| POST | /api/v1/auth/social-login | Google/FB login |
| GET | /api/v1/recharge/categories | All service categories |
| GET | /api/v1/recharge/operators | Operators by category |
| GET | /api/v1/recharge/plans | Plans by operator+circle |
| POST | /api/v1/recharge/initiate | Do a recharge/bill pay |
| GET | /api/v1/recharge/status/{id} | Check status |
| POST | /api/v1/recharge/dispute/{id} | Raise dispute |
| GET | /api/v1/wallet/balance | Wallet balance |
| GET | /api/v1/wallet/transactions | Wallet history |
| POST | /api/v1/wallet/fund-request | Add money request |
| GET | /api/v1/admin/dashboard/stats | Dashboard analytics |
| GET | /api/v1/admin/users | User management |
| GET | /api/v1/admin/transactions | All transactions |
| GET | /api/v1/admin/apis | Recharge API list |
| POST | /api/v1/admin/apis | Add new API |
| POST | /api/v1/admin/apis/circle-switch | Circle API switch |
| POST | /api/v1/admin/apis/user-switch | User API switch |
| GET | /api/v1/admin/reports/recharge | Recharge report |
| GET | /api/v1/admin/reports/recharge/export-csv | Download CSV |
| GET | /api/v1/admin/reports/fund-orders | Fund order report |
| GET | /api/v1/admin/reports/api-performance | API success rates |

---

## 🔐 DEFAULT ADMIN LOGIN

```
Email:    admin@rechargeapp.com
Password: Admin@123
```
**Change this immediately after first login!**

---

## 💡 CONNECT YOUR RECHARGE API (e.g., RCGATE / Recharge1)

1. Go to **Admin Panel → Recharge APIs → Add New**
2. Fill in:
   - API Name: e.g., "RCGATE"
   - API URL: e.g., https://rcgate.in/api/recharge
   - Status Check URL, Balance URL
   - API Key & Secret (from your API provider)
3. Go to **API Operator Mapping** and map each operator to its code in that API
4. Go to **Circle Switch** to configure which circle uses which API
5. Enable the API (InSwitch = ON)

---

## 📦 NEXT STEPS

After backend is running:

1. **Angular Admin Panel** — Build the admin dashboard (next module)
2. **Angular User Web** — Build the user-facing web app
3. **Flutter Mobile App** — Android + iOS app
4. **Connect Razorpay** — For wallet top-up payments
5. **Connect Fast2SMS** — For OTP and notifications
