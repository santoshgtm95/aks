import React, { lazy, Suspense } from "react";
import {
  BrowserRouter as Router,
  Routes,
  Route,
  Navigate,
} from "react-router-dom";
import { AuthProvider, useAuth } from "./context/AuthContext";
import { NotificationProvider } from "./context/NotificationContext";
import Layout from "./components/Layout";
import Login from "./pages/Login/index";
// Page JS is lazy-loaded below, but all page CSS stays in the main bundle, in the original
// import order: some pages rely on classes defined in other pages' CSS (e.g. category-* colours).
import "./components/Modal.css";
import "./pages/Dashboard/index.css";
import "./pages/Inventory/index.css";
import "./pages/WarehouseManagement/index.css";
import "./pages/Sales/index.css";
import "./pages/Staff/index.css";
import "./pages/Worker/index.css";
import "./pages/PermissionManagement/index.css";
import "./pages/MessLabour/index.css";
import "./pages/PurifierManagement/index.css"; // before Purification: Purification embeds PurifierManagement
import "./pages/Purification/index.css";
import "./pages/Refinement/index.css";
import "./pages/RefinementWorkerManagement/index.css";
import "./pages/WashGrading/index.css";
import "./pages/WashGradingWorkerManagement/index.css";
import "./pages/MessLabourWorkerManagement/index.css";
import "./pages/SingleDoubleDrawnWorkerManagement/index.css";
import "./pages/SingleDoubleDrawn/index.css";
import "./pages/SemiExport/index.css";
import "./pages/SemiExportPurchase/index.css";
import "./pages/Sales6/index.css";
import "./pages/ExchangeRates/index.css";
import "./pages/CashFlow/index.css";
import "./pages/AuditLogs/index.css";
import "./pages/Report/index.css";
const Dashboard = lazy(() => import("./pages/Dashboard/index"));
const Inventory = lazy(() => import("./pages/Inventory/index"));
const WarehouseManagement = lazy(() => import("./pages/WarehouseManagement/index"));
const Sales = lazy(() => import("./pages/Sales/index"));
const Staff = lazy(() => import("./pages/Staff/index"));
const WorkerPage = lazy(() => import("./pages/Worker/index"));
const PermissionManagement = lazy(() => import("./pages/PermissionManagement/index"));

const MessLabour = lazy(() => import("./pages/MessLabour/index"));
const Purification = lazy(() => import("./pages/Purification/index"));
const PurifierManagement = lazy(() => import("./pages/PurifierManagement/index"));
const Refinement = lazy(() => import("./pages/Refinement/index"));
const RefinementWorkerManagement = lazy(() => import("./pages/RefinementWorkerManagement/index"));
const WashGrading = lazy(() => import("./pages/WashGrading/index"));
const WashGradingWorkerManagement = lazy(() => import("./pages/WashGradingWorkerManagement/index"));
const MessLabourWorkerManagement = lazy(() => import("./pages/MessLabourWorkerManagement/index"));
const SingleDoubleDrawnWorkerManagement = lazy(() => import("./pages/SingleDoubleDrawnWorkerManagement/index"));
const SingleDoubleDrawn = lazy(() => import("./pages/SingleDoubleDrawn/index"));
const SemiExport = lazy(() => import("./pages/SemiExport/index"));
const SemiExportPurchase = lazy(() => import("./pages/SemiExportPurchase/index"));
const Sales6 = lazy(() => import("./pages/Sales6/index"));
const ExchangeRates = lazy(() => import("./pages/ExchangeRates/index"));
const CashFlow = lazy(() => import("./pages/CashFlow/index"));
const AuditLogs = lazy(() => import("./pages/AuditLogs/index"));
const Report = lazy(() => import("./pages/Report/index"));

const ProtectedRoute: React.FC<{
  children: React.ReactNode;
  permission?: string;
  adminOnly?: boolean;
}> = ({ children, permission, adminOnly }) => {
  const { user, isAuthenticated, hasPermission, loading } = useAuth();

  if (loading) {
    return <div className="spinner"></div>;
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" />;
  }

  if (adminOnly && user?.roleName !== "Owner") {
    return <Navigate to="/dashboard" />;
  }

  if (permission && !hasPermission(permission)) {
    return <Navigate to="/dashboard" />;
  }

  return <>{children}</>;
};

const App: React.FC = () => {
  return (
    <AuthProvider>
      <NotificationProvider>
        <Router>
          {/* Route-level code splitting: each page (and its CSS) loads on first visit */}
          <Suspense fallback={<div className="spinner"></div>}>
          <Routes>
            <Route path="/login" element={<Login />} />

            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <Layout />
                </ProtectedRoute>
              }
            >
              <Route index element={<Navigate to="/dashboard" />} />
              <Route
                path="dashboard"
                element={
                  <ProtectedRoute permission="Dashboard.View">
                    <Dashboard />
                  </ProtectedRoute>
                }
              />
              <Route
                path="warehouse"
                element={
                  <ProtectedRoute permission="Inventory.View">
                    <Inventory />
                  </ProtectedRoute>
                }
              />
              <Route
                path="warehouses"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <WarehouseManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="purifiers"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <PurifierManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="single-double-drawn-workers"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <SingleDoubleDrawnWorkerManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="sales"
                element={
                  <ProtectedRoute permission="Sales.View">
                    <Sales />
                  </ProtectedRoute>
                }
              />
              <Route
                path="mess-labour"
                element={
                  <ProtectedRoute permission="MessLabour.View">
                    <MessLabour />
                  </ProtectedRoute>
                }
              />
              <Route
                path="purification"
                element={
                  <ProtectedRoute permission="Sales2.View">
                    <Purification />
                  </ProtectedRoute>
                }
              />
              <Route
                path="refinement"
                element={
                  <ProtectedRoute permission="Refinement.View">
                    <Refinement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="refinement-workers"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <RefinementWorkerManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="wash-grading"
                element={
                  <ProtectedRoute permission="WashGrading.View">
                    <WashGrading />
                  </ProtectedRoute>
                }
              />
              <Route
                path="wash-grading-workers"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <WashGradingWorkerManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="mess-labour-workers"
                element={
                  <ProtectedRoute permission="Warehouse.View">
                    <MessLabourWorkerManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="single-double-drawn"
                element={
                  <ProtectedRoute permission="SingleDoubleDrawn.View">
                    <SingleDoubleDrawn />
                  </ProtectedRoute>
                }
              />
              <Route
                path="semi-export-purchase"
                element={
                  <ProtectedRoute permission="SemiExportPurchase.View">
                    <SemiExportPurchase />
                  </ProtectedRoute>
                }
              />
              <Route
                path="semi-export"
                element={
                  <ProtectedRoute permission="SemiExport.View">
                    <SemiExport />
                  </ProtectedRoute>
                }
              />
              <Route
                path="sales6"
                element={
                  <ProtectedRoute permission="Sales6.View">
                    <Sales6 />
                  </ProtectedRoute>
                }
              />
              <Route
                path="cash-flow"
                element={
                  <ProtectedRoute permission="CashFlow.View">
                    <CashFlow />
                  </ProtectedRoute>
                }
              />
              <Route
                path="staff"
                element={
                  <ProtectedRoute permission="Staff.View">
                    <Staff />
                  </ProtectedRoute>
                }
              />
              <Route
                path="workers"
                element={
                  <ProtectedRoute permission="Workers.View">
                    <WorkerPage />
                  </ProtectedRoute>
                }
              />
              <Route
                path="permissions"
                element={
                  <ProtectedRoute permission="Permissions.Manage">
                    <PermissionManagement />
                  </ProtectedRoute>
                }
              />
              <Route
                path="exchange-rates"
                element={
                  <ProtectedRoute permission="Permissions.Manage">
                    <ExchangeRates />
                  </ProtectedRoute>
                }
              />
              <Route
                path="audit-logs"
                element={
                  <ProtectedRoute adminOnly={true}>
                    <AuditLogs />
                  </ProtectedRoute>
                }
              />
              <Route
                path="report"
                element={
                  <ProtectedRoute permission="Dashboard.View">
                    <Report />
                  </ProtectedRoute>
                }
              />
            </Route>

            <Route path="*" element={<Navigate to="/dashboard" />} />
          </Routes>
          </Suspense>
        </Router>
      </NotificationProvider>
    </AuthProvider>
  );
};

export default App;
