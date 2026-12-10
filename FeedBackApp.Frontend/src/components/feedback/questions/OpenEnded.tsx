import QuestionWrapper from "@/components/feedback/questions/QuestionWrapper";
import type { BaseQuestionProps } from "@/components/feedback/questions/types";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { useTranslation } from "react-i18next";

export default function OpenEnded({
  q,
  index,
  value,
  onChange,
  isInvalid,
  description,
}: BaseQuestionProps) {
  const { t } = useTranslation();

  const v = String(value ?? "");
  return (
    <QuestionWrapper isInvalid={isInvalid}>
      <div className="flex flex-col gap-1">
        <Label className="font-medium">
          {index}. {q.text}
        </Label>
        {description && (
          <span className="text-sm text-muted-foreground">{description}</span>
        )}
      </div>
      <Textarea
        value={v}
        onChange={(e) => onChange(e.target.value)}
        placeholder={t("questions.openEndedPlaceholder")}
        maxLength={300}
      />
      <p className="text-xs text-muted-foreground">
        {t("questions.characterCount", {
          current: v.trim().length,
          max: 300,
          min: 20,
        })}
      </p>{" "}
    </QuestionWrapper>
  );
}
