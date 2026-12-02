import LikertScale from "@/components/feedback/questions/LikertScale";
import MultinomialSingleChoice from "@/components/feedback/questions/MultinomialSingleChoice";
import MultinomialSingleChoiceOther from "@/components/feedback/questions/MultinomialSingleChoiceOther";
import { Question } from "@/models/StudentContext";
import DateQuestion from "./questions/Date";
import DropDownQuestion from "./questions/DropDown";
import MultipleChoice from "./questions/MultipleChoice";
import NumberQuestion from "./questions/Number";
import OpenEnded from "./questions/OpenEnded";

type Props = {
    q: Question;
    index: number;
    value: string | string[];
    onChange: (val: string | string[]) => void;
    isInvalid?: boolean;
    description?: string;
    readOnly?: boolean;
    parentValue?: string;
    parentQuestion?: Question;
};

export default function DynamicQuestion({ q, index, value, onChange, isInvalid, description, readOnly, parentValue, parentQuestion }: Props) {

   switch (q.type) {
        case "LikertScaleOneToFive": {
            return (
                <LikertScale
                    q={q}
                    index={index}
                    value={String(value ?? "")}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description} />
            );
        }

        case "MultinomialSingleChoice": {
            return (
                <MultinomialSingleChoice
                    q={q}
                    index={index}
                    value={String(value ?? "")}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description} />
            );
        }

        case "MultinomialSingleChoiceOther": {
            return (
                <MultinomialSingleChoiceOther
                    q={q}
                    index={index}
                    value={String(value ?? "")}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description} />
            );
        }
        case "MultipleChoice": {
            return (
                <MultipleChoice
                    q={q}
                    index={index}
                    value={Array.isArray(value) ? value : []}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description} />
            );
        }

        case "OpenEnded": {
            return (
                <OpenEnded
                    q={q}
                    index={index}
                    value={String(value ?? "")}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description} />
            );
        }
        case "Number":
            return <NumberQuestion q={q} index={index} value={String(value ?? "")}
                                onChange={(val) => onChange(val)} isInvalid={isInvalid} description={description} />;

        case "Date":
            return <DateQuestion q={q} index={index} value={String(value ?? "")}
                                onChange={(val) => onChange(val)} isInvalid={isInvalid} description={description} />;

        case "DropDown":
            return (
                <DropDownQuestion
                q={q}
                index={index}
                value={typeof value === "string" ? value : ""}
                onChange={(val) => onChange(val)}
                isInvalid={isInvalid}
                description={description}
                readOnly={readOnly}
                />
            );  
                
        case "FilteredDropDown": {
            const visibleItems = parentValue
                ? (q.dropDownItems ?? []).filter((item) => item.parentId === parentValue)
                : [];

            const parentIsOther = Boolean(
                parentValue &&
                parentQuestion?.allowOther &&
                !parentQuestion.dropDownItems?.some((item) => item.id === parentValue)
            );

            return (
                <DropDownQuestion
                    q={{ ...q, dropDownItems: visibleItems }}
                    index={index}
                    value={typeof value === "string" ? value : ""}
                    onChange={(val) => onChange(val)}
                    isInvalid={isInvalid}
                    description={description}
                    emptyPlaceholder={
                    parentValue ? "No options available" : "Select an option above first"
                    }
                    forceOtherInput={parentIsOther}
                    readOnly={readOnly || !parentValue}
                />
            );
        }
        default:
            return null;
    }
}