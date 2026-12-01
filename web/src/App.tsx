import { lazy, Suspense } from "react";
import { Navigate, Outlet, Route, Routes } from "react-router-dom";
import { useAuth } from "@/hooks/useAuth";
import { useConfig } from "@/hooks/useConfig";
import { errorMessage } from "@/lib/api";
import { NotificationPolling } from "@/hooks/useNotifications";
import AuthPage from "@/pages/AuthPage";
import HomePage from "@/pages/HomePage";
const MoGuardDeveloperConsole = lazy(
  () => import("@/pages/MoGuardDeveloperConsole"),
);
const ChangeRequestDecisionPage = lazy(
  () => import("@/pages/ChangeRequestDecisionPage"),
);
const TransferPage = lazy(() => import("@/pages/TransferPage"));
const TransferSuccessPage = lazy(() => import("@/pages/TransferSuccessPage"));
const GuardiansPage = lazy(() => import("@/pages/GuardiansPage"));
const ProtectionSettingsPage = lazy(
  () => import("@/pages/ProtectionSettingsPage"),
);
const MoGuardWaitingRelative = lazy(
  () => import("@/pages/MoGuardWaitingRelative"),
);
const MoGuardRelativeApproval = lazy(
  () => import("@/pages/MoGuardRelativeApproval"),
);
const NotificationsPage = lazy(() => import("@/pages/NotificationsPage"));
function RequireAuth() {
  const { token } = useAuth();
  return token ? <Outlet /> : <Navigate to="/login" replace />;
}
export default function App() {
  const config = useConfig();
  return (
    <>
      <NotificationPolling />
      {config.isError && (
        <div
          role="alert"
          className="mx-auto flex max-w-[430px] flex-wrap items-center gap-2 bg-amber-100 p-3 text-sm text-amber-950"
        >
          {errorMessage(config.error)}
          <button
            type="button"
            className="pressable mg-button mg-secondary"
            onClick={() => void config.refetch()}
          >
            Tải lại cấu hình
          </button>
        </div>
      )}
      <Suspense
        fallback={
          <p role="status" className="mx-auto max-w-[430px] p-6">
            Đang tải màn hình…
          </p>
        }
      >
        <Routes>
          <Route path="/login" element={<AuthPage key="login" />} />
          <Route
            path="/register"
            element={<AuthPage key="register" register />}
          />
          <Route path="/console" element={<MoGuardDeveloperConsole />} />
          <Route element={<RequireAuth />}>
            <Route
              path="/transfers/:id/waiting"
              element={<MoGuardWaitingRelative />}
            />
            <Route
              path="/guardian-requests/:requestId"
              element={<MoGuardRelativeApproval />}
            />
            <Route path="/notifications" element={<NotificationsPage />} />
            <Route index element={<HomePage />} />
            <Route path="/transfer" element={<TransferPage />} />
            <Route path="/guardians" element={<GuardiansPage />} />
            <Route
              path="/settings/protection"
              element={<ProtectionSettingsPage />}
            />
            <Route
              path="/transfers/:id/success"
              element={<TransferSuccessPage />}
            />
            <Route
              path="/change-requests/:requestId"
              element={<ChangeRequestDecisionPage />}
            />
          </Route>
          <Route
            path="*"
            element={
              <div className="mx-auto max-w-[430px] p-6">
                <h1 className="font-bold">Trang không tồn tại</h1>
                <a className="mg-button mg-primary pressable mt-4" href="/">
                  Về trang chủ
                </a>
              </div>
            }
          />
        </Routes>
      </Suspense>
    </>
  );
}
