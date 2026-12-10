import QuestionWrapper from "@/components/feedback/questions/QuestionWrapper";
import type { BaseQuestionProps } from "@/components/feedback/questions/types";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useTranslation } from "react-i18next";

export default function NumberQuestion({
  q,
  index,
  value,
  onChange,
  isInvalid,
  description,
}: BaseQuestionProps) {
  const { t } = useTranslation();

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
      <Input
        type="number"
        inputMode="decimal"
        step="any"
        value={String(value ?? "")}
        onChange={(e) => onChange(e.target.value)}
        onWheel={(e) => e.currentTarget.blur()} // görgetésre ne változzon az érték
        placeholder={t("questions.numberPlaceholder")}
        className="max-w-xs"
      />
    </QuestionWrapper>
  );
}
