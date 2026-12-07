import { useEffect, useRef, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { apiClient } from "../services/apiClient";
import Logo from "../ui/Logo";

function ConfirmEmail() {
  const [params] = useSearchParams();
  const token = params.get("token");
  const [status, setStatus] = useState(token ? "loading" : "error");
  const called = useRef(false);

  useEffect(() => {
    if (!token || called.current) return;
    called.current = true; // StrictMode runs effects twice in dev; the token is single-use
    apiClient(`Users/confirm-email?token=${encodeURIComponent(token)}`, { method: "POST" })
      .then((res) => setStatus(res.ok ? "success" : "error"))
      .catch(() => setStatus("error"));
  }, [token]);

  return (
    <div className="flex justify-center bg-gradient-bg opacity-80 h-screen">
      <div className="bg-white p-10 lg:w-[60rem] h-fit mt-[7%] rounded-3xl">
        <Logo size="w-[250px] mb-5" color="black" />
        {status === "loading" && <h1 className="text-3xl text-basic">Confirming your email...</h1>}
        {status === "success" && (
          <>
            <h1 className="text-3xl text-basic">Your email is confirmed!</h1>
            <p className="text-xl text-lightText mt-5">
              You can now <Link className="text-secondary underline" to="/login">log in</Link>.
            </p>
          </>
        )}
        {status === "error" && (
          <>
            <h1 className="text-3xl text-basic">This link is invalid or has expired.</h1>
            <p className="text-xl text-lightText mt-5">
              Try to <Link className="text-secondary underline" to="/login">log in</Link> to request a new one,
              or use the re-send button on the sign-up confirmation page.
            </p>
          </>
        )}
      </div>
    </div>
  );
}

export default ConfirmEmail;