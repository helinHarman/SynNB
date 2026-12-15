
import {
  BrowserRouter,
  Routes,
  Route,
  Navigate,
  Outlet,
  useLocation,
} from "react-router-dom";

import Tutorial from "./pages/Tutorial.jsx";
import ForgotPassword from "./pages/ForgotPassword.jsx";
import ResetPassword from "./pages/ResetPassword.jsx";
import Login from "./pages/Login.jsx";
import Register from "./pages/Register.jsx";
import Participant from "./pages/Participant.jsx";
import TestSelection from "./pages/TestSelection.jsx";
import LevelSelection from "./pages/LevelSelection.jsx";
import CreateStimulus from "./pages/CreateStimulus.jsx";
import Test from "./pages/Test.jsx";
import TestResult from "./pages/TestResult.jsx";
import ResearcherPanel from "./pages/ResearcherPanel.jsx";
import UserProfile from "./pages/UserProfile.jsx";
import Home from "./pages/Home.jsx";

// Araştırmacı paneli için giriş kontrolü
function ResearcherRoute() {
  const location = useLocation();
  const savedUser = localStorage.getItem("synnbUser");

  if (!savedUser) {
    return (
      <Navigate
        to="/login"
        replace
        state={{ from: location }}
      />
    );
  }

  try {
    const user = JSON.parse(savedUser);

    if (!user || !user.id) {
      localStorage.removeItem("synnbUser");

      return (
        <Navigate
          to="/login"
          replace
          state={{ from: location }}
        />
      );
    }
  } catch {
    localStorage.removeItem("synnbUser");

    return (
      <Navigate
        to="/login"
        replace
        state={{ from: location }}
      />
    );
  }

  return <Outlet />;
}

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route
          path="/"
          element={<Home />}
        />

        <Route
          path="/forgot-password"
          element={<ForgotPassword />}
        />

        <Route
          path="/reset-password"
          element={<ResetPassword />}
        />

        <Route
          path="/login"
          element={<Login />}
        />

        <Route
          path="/register"
          element={<Register />}
        />

        {/* Giriş gerektiren araştırmacı paneli */}
        <Route element={<ResearcherRoute />}>
          <Route
            path="/researcher"
            element={<ResearcherPanel />}
          />
        </Route>

        <Route
          path="/profile"
          element={<UserProfile />}
        />

        <Route
          path="/participant"
          element={<Participant />}
        />

        <Route
          path="/test-selection"
          element={<TestSelection />}
        />

        <Route
          path="/level"
          element={<LevelSelection />}
        />
        <Route
          path="/tutorial"
          element={<Tutorial />}
        />
        <Route
          path="/test"
          element={<Test />}
        />

        <Route
          path="/create-stimulus"
          element={<CreateStimulus />}
        />

        <Route
          path="/test-result"
          element={<TestResult />}
        />
      </Routes>
    </BrowserRouter>
  );
}

export default App;
