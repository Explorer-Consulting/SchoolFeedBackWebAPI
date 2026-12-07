import { GoogleLogin, CredentialResponse } from '@react-oauth/google'
import { useNavigate } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { useReviews } from '@/hooks/useReviews'
import { useAuthStore } from '@/hooks/useAuth'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Button } from '@/components/ui/button'
import { LanguageSwitcher } from '@/components/ui/language-switcher'
import { Loader2, Mail } from 'lucide-react'
import { FaMicrosoft, FaLinkedinIn } from "react-icons/fa";
import { useLinkedIn } from 'react-linkedin-login-oauth2'
import { useState, useRef, useEffect } from 'react'
import { useToast } from '@/hooks/useToast'
import { PublicClientApplication } from "@azure/msal-browser";

export default function SocialAuthApp() {
  const navigate = useNavigate();
  const { t } = useTranslation();

  const loginRequired = new URLSearchParams(window.location.search).get("loginRequired") === "1";

  const setUser = useAuthStore((state) => state.setUser)
  const [email, setEmail] = useState('')
  const { toast } = useToast()

  const {
    sendOTP,
    isSendingOTP,
    loginWithGoogle,
    loginWithMicrosoft,
    loginWithLinkedIn,
    isLoggingIn,
    isLoggingInMicrosoft,
    isLoggingInLinkedIn
  } = useReviews()

  const handleSuccess = (user: any) => {
    setUser(user)

    const params = new URLSearchParams(window.location.search)
    const returnTo = params.get('returnTo')
    if (returnTo) {
      navigate(returnTo)
      return
    }

    if (user.role === 'Admin') {
      navigate("/dashboard/admin")
    } else if (user.role === 'Student') {
      navigate("/dashboard/student/")
    } else {
      navigate("/no-access")
    }
  }

  const handleError = (e: any) => {
    if (e.response?.status === 403) {
      navigate("/no-access")
    } else {
      navigate("/no-access")
      console.error(e)
    }
  }

  const enabledProviders = (import.meta.env.VITE_ENABLED_LOGIN_PROVIDERS || "")
                            .split(",")
                            .map((p) => p.trim());

  const onGoogleSuccess = (resp: CredentialResponse) => {
    const idToken = resp?.credential;
    if (!idToken) return console.error("No ID token from Google");

    loginWithGoogle(idToken, {
      onSuccess: handleSuccess,
      onError: handleError,
    });
  };

  const onMicrosoftLogin = async () => {
    try {
      const tenantId = import.meta.env.VITE_MICROSOFT_TENANT_ID;
      const msalInstance = new PublicClientApplication({
        auth: {
          clientId: import.meta.env.VITE_MICROSOFT_CLIENT_ID,
          authority: `https://login.microsoftonline.com/${tenantId}`,
          redirectUri: window.location.origin,
        },
      });

      await msalInstance.initialize();

      const response = await msalInstance.loginPopup({
        scopes: ["openid", "profile", "email", "User.Read"],
      });

      const idToken = response.idToken;
      if (!idToken) throw new Error("No idToken received");

      loginWithMicrosoft(idToken, {
        onSuccess: handleSuccess,
        onError: handleError,
      });

    } catch (err) {
      console.error("Microsoft login cancelled or failed", err);
    }
  };

  const { linkedInLogin } = useLinkedIn({
    clientId: import.meta.env.VITE_LINKEDIN_CLIENT_ID,
    redirectUri: `${window.location.origin}/auth/linkedin/callback`,
    scope: 'openid profile email',
    onSuccess: (code) => {
      loginWithLinkedIn(code, { onSuccess: handleSuccess, onError: handleError });
    },
    onError: (error) => {
      console.error('LinkedIn login failed!', error);
    },
  });

  const handleEmailLogin = async () => {
    if (!email || !email.includes('@')) {
      toast({
        title: t('auth.errorTitle'),
        description: t('auth.invalidEmail'),
        variant: "destructive"
      })
      return
    }

    sendOTP(email, {
      onSuccess: () => {
        toast({
          title: t('auth.otpSentTitle'),
          description: t('auth.otpSentDescription', { email }),
        })

        setTimeout(() => {
          navigate('/passwordless-otp-login', { state: { email } })
        }, 3000)
      },
      onError: (e: any) => {
        toast({
          title: t('auth.errorTitle'),
          description: e.response?.data?.message || t('auth.otpSendFailed'),
          variant: "destructive"
        })
      }
    })
  }

  const buttonAreaRef = useRef<HTMLDivElement>(null)
  const [googleBtnWidth, setGoogleBtnWidth] = useState(280)

  useEffect(() => {
    const el = buttonAreaRef.current
    if (!el) return
    const observer = new ResizeObserver(entries => {
      for (const entry of entries) {
        setGoogleBtnWidth(Math.floor(entry.contentRect.width))
      }
    })
    observer.observe(el)
    return () => observer.disconnect()
  }, [])

  return (
    <main className="min-h-screen grid place-items-center px-4">
      <div className="w-full max-w-sm flex flex-col gap-3">
        <div className="flex justify-end">
          <LanguageSwitcher />
        </div>
        <Card className="w-full">
          <CardHeader className="text-center">
            <CardTitle className="text-2xl">{t('auth.loginTitle')}</CardTitle>
            {loginRequired && (
              <p
                role="alert"
                className="mb-4 rounded-md border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900"
              >
                {t('auth.loginRequired')}
              </p>
            )}
            <p className="text-sm text-muted-foreground">
              {t('auth.socialLoginSubtitle')}
            </p>
          </CardHeader>
          <CardContent ref={buttonAreaRef} className="flex flex-col items-center gap-4">
            {enabledProviders.includes("Google") && (
              <GoogleLogin
                onSuccess={onGoogleSuccess}
                onError={() => console.error("Google login failed")}
                useOneTap
                auto_select
                theme="outline"
                size="large"
                shape="pill"
                text="continue_with"
                logo_alignment="center"
                width={String(googleBtnWidth)}
              />
            )}
            {enabledProviders.includes("Microsoft") && (
              <button
                onClick={onMicrosoftLogin}
                className="flex items-center justify-center gap-3 bg-gray-800 hover:bg-gray-900 text-white font-medium py-2 px-4 rounded-full shadow-md transition-all duration-300 w-full"
              >
                <FaMicrosoft className="w-5 h-5" />
                Microsoft
              </button>
            )}
            {enabledProviders.includes("LinkedIn") && (
              <button
                onClick={linkedInLogin}
                className="flex items-center justify-center gap-3 bg-blue-500 hover:bg-blue-600 text-white font-medium py-2 px-4 rounded-full shadow-md transition-all duration-300 w-full"
              >
                <FaLinkedinIn className="w-5 h-5" />
                LinkedIn
              </button>
            )}
            {isLoggingIn && <Status text={t('auth.googleLoggingIn')} />}
            {isLoggingInMicrosoft && <Status text={t('auth.microsoftLoggingIn')} />}
            {isLoggingInLinkedIn && <Status text={t('auth.linkedinLoggingIn')} />}
          </CardContent>

          <div className="w-full border-t pt-6">
            <CardHeader className="text-center pb-4">
              <p className="text-sm text-muted-foreground">
                {t('auth.emailLoginSubtitle')}
              </p>
            </CardHeader>
            <CardContent className="flex flex-col gap-4">
              <div className="relative">
                <Mail className="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  type="email"
                  placeholder={t('auth.emailPlaceholder')}
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' && !isSendingOTP) {
                      handleEmailLogin()
                    }
                  }}
                  className="pl-10"
                />
              </div>
              <Button
                onClick={handleEmailLogin}
                disabled={!email || !email.includes('@') || isSendingOTP}
                className="w-full"
              >
                {isSendingOTP ? (
                  <>
                    <Loader2 className="h-4 w-4 animate-spin" />
                    {t('auth.sendingOtpButton')}
                  </>
                ) : (
                  t('auth.sendOtpButton')
                )}
              </Button>
            </CardContent>
          </div>
        </Card>
      </div>
    </main>
  )
}

function Status({ text }: { text: string }) {
  return (
    <div className="inline-flex items-center gap-2 text-sm text-muted-foreground">
      <Loader2 className="h-4 w-4 animate-spin" />
      {text}
    </div>
  )
}
