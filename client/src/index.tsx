import { createRoot } from "react-dom/client";
import "bootstrap/dist/css/bootstrap.css";
import "react-loading-skeleton/dist/skeleton.css";
import "./index.css";
import "@fortawesome/fontawesome-free/css/all.css";
import App from "./App";

createRoot(document.getElementById("root")!).render(<App />);
