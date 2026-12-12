import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import toast from "react-hot-toast";
import { apiClient } from "../services/apiClient";
import Logo from "../ui/Logo";
import FormRow from "../ui/FormRow";
import PasswordFormRow from "../ui/PasswordFormRow";
import Button from "../ui/Button";
import SpinnerMini from "../ui/SpinnerMini";

function ResetPassword() {
  const [params] = useSearchParams();
  const token = params.get("token");
  const navigate = useNavigate();
  const [loading, setLoading] = useState(false);
  const { register, handleSubmit, formState: { errors }, watch } = useForm();

  async function onSubmit(data) {
    setLoading(true);
    try {
      const res = await apiClient("Users/reset-password", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ token, newPassword: data.Password }),
      });
      if (res.ok) {
        toast.success("Password updated. You can now log in.");
        navigate("/login");
      } else {
        toast.error("This link is invalid or has expired.");
      }
    } catch {
      toast.error("Something went wrong. Please try again.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="flex justify-center bg-gradient-bg opacity-80 min-h-screen">
      <div className="bg-white p-10 lg:w-[40rem] h-fit mt-[7%] rounded-3xl">
        <Logo size="w-[250px] mb-5" color="black" />
        {!token ? (
          <>
            <h1 className="text-3xl text-basic">This link is invalid.</h1>
            <p className="text-xl text-lightText mt-5">
              Go back to <Link className="text-secondary underline" to="/login">log in</Link> and request a new one.
            </p>
          </>
        ) : (
          <form onSubmit={handleSubmit(onSubmit)}>
            <h1 className="text-3xl text-basic mb-5">Set a new password</h1>
            <PasswordFormRow register={register} errors={errors} label="New Password" />
            <FormRow
              type="password"
              errors={errors}
              register={register}
              FieldName="ConfirmPassword"
              rules={{
                required: "Confirm password is required",
                validate: (value) => value === watch("Password") || "Passwords do not match",
              }}
              label="Confirm Password"
            />
            <div className="mt-5">
              <Button variant="save" type="submit">
                {loading ? <SpinnerMini /> : "Save Password"}
              </Button>
            </div>
          </form>
        )}
      </div>
    </div>
  );
}

export default ResetPassword;