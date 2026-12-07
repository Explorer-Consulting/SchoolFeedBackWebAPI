import { useNavigate, useLocation } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { useReviews } from '@/hooks/useReviews'
import { useAuthStore } from '@/hooks/useAuth'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Button } from '@/components/ui/button'
import { LanguageSwitcher } from '@/components/ui/language-switcher'
import { Loader2, Mail, ArrowLeft } from 'lucide-react'
import { useState, useEffect } from 'react'
import { useToast } from '@/hooks/useToast'
import { User, Role } from '@/models/User'

export default function PasswordlessOTPLogin() {
  const navigate = useNavigate()
  const location = useLocation()
  const { t } = useTranslation()
  const setUser = useAuthStore((state) => state.setUser)
  const [otp, setOtp] = useState('')
  const [email, setEmail] = useState<string>('')
  const { toast } = useToast()

  const { sendOTP, isSendingOTP, verifyOTP, isVerifyingOTP } = useReviews()

  useEffect(() => {
    const stateEmail = location.state?.email
    if (stateEmail) {
      setEmail(stateEmail)
    } else {
      navigate('/')
    }
  }, [location.state, navigate])

  const handleResendOTP = () => {
    if (!email) return

    sendOTP(email, {
      onSuccess: () => {
        toast({
          title: t('auth.otpResentTitle'),
          description: t('auth.otpResentDescription', { email }),
        })
      },
      onError: (e: any) => {
        toast({
          title: t('auth.errorTitle'),
          description: e.response?.data?.message || t('auth.otpResendFailed'),
          variant: "destructive"
        })
      }
    })
  }

  const handleVerifyOTP = () => {
    if (!otp || otp.length < 6 || !email) {
      toast({
        title: t('auth.errorTitle'),
        description: t('auth.invalidOtpCode'),
        variant: "destructive"
      })
      return
    }

    verifyOTP({ email, code: otp }, {
      onSuccess: (data: any) => {
        const user: User = {
          email: data.email,
          role: data.role === 'Admin' ? Role.Admin : Role.Student,
          firstName: '',
          lastName: ''
        }

        setUser(user)

        toast({
          title: t('auth.loginSuccessTitle'),
          description: t('auth.loginSuccessDescription', { email: data.email }),
        })

        setTimeout(() => {
          if (data.role === 'Admin') {
            navigate('/dashboard/admin')
          } else {
            navigate('/dashboard/student')
          }
        }, 1000)
      },
      onError: (e: any) => {
        toast({
          title: t('auth.errorTitle'),
          description: e.response?.data?.message || t('auth.invalidOrExpiredOtp'),
          variant: "destructive"
        })
        setOtp('')
      }
    })
  }

  return (
    <main className="min-h-screen grid place-items-center px-4">
      <div className="w-full max-w-sm flex flex-col gap-3">
        <div className="flex justify-end">
          <LanguageSwitcher />
        </div>
        <Card className="w-full">
          <CardHeader className="text-center">
            <CardTitle className="text-2xl">{t('auth.otpVerifyTitle')}</CardTitle>
            <p className="text-sm text-muted-foreground">
              {t('auth.otpVerifySubtitle')}
            </p>
          </CardHeader>
          <CardContent className="flex flex-col gap-6">
            {email && (
              <div className="flex items-center gap-2 justify-center p-3 bg-muted rounded-md">
                <Mail className="h-4 w-4 text-muted-foreground" />
                <div className="text-center">
                  <p className="text-xs text-muted-foreground">{t('auth.emailLabel')}</p>
                  <p className="text-sm font-medium">{email}</p>
                </div>
              </div>
            )}

            <div className="space-y-2">
              <label htmlFor="otp" className="text-sm font-medium">
                {t('auth.otpCodeLabel')}
              </label>
              <Input
                id="otp"
                type="text"
                placeholder="000000"
                value={otp}
                onChange={(e) => {
                  const value = e.target.value.replace(/\D/g, '').slice(0, 6)
                  setOtp(value)
                }}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') {
                    handleVerifyOTP()
                  }
                }}
                maxLength={6}
                className="text-center text-2xl tracking-[0.5em] font-mono h-14"
              />
            </div>

            <Button
              onClick={handleVerifyOTP}
              disabled={!otp || otp.length < 6 || isVerifyingOTP}
              className="w-full"
              size="lg"
            >
              {isVerifyingOTP ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  {t('auth.verifyingButton')}
                </>
              ) : (
                t('auth.verifyButton')
              )}
            </Button>

            <div className="text-center space-y-2">
              <button
                onClick={handleResendOTP}
                disabled={isSendingOTP || !email}
                className="text-sm text-primary hover:underline disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
              >
                {isSendingOTP ? (
                  <span className="inline-flex items-center gap-2">
                    <Loader2 className="h-3 w-3 animate-spin" />
                    {t('auth.resendingOtpButton')}
                  </span>
                ) : (
                  t('auth.resendOtpButton')
                )}
              </button>
            </div>

            <Button
              variant="outline"
              onClick={() => navigate('/')}
              className="w-full"
            >
              <ArrowLeft className="h-4 w-4 mr-2" />
              {t('auth.backToLogin')}
            </Button>
          </CardContent>
        </Card>
      </div>
    </main>
  )
}
