import { useNavigate } from "react-router-dom";
import { useState } from "react";

function CreateStimulus(isSpatial, nBackLevel) {
  const symbols = isSpatial
    ? [0, 1, 2, 3, 4, 5, 6, 7, 8]
    : ["A", "B", "C", "D", "E", "F"]

  const sequence = []
  const totalTrials = 20 +nBackLevel

  for (let i = 0; i < totalTrials; i++) {
    // İlk N denemede karşılaştırılacak önceki uyaran yok.
    if (i < nBackLevel) {
      const randomIndex = Math.floor(
        Math.random() * symbols.length
      )

      sequence.push(symbols[randomIndex])
      continue
    }

    const isTarget = Math.random() < 0.35

    if (isTarget) {
      // N adım önceki uyaranı tekrar göster.
      sequence.push(sequence[i - nBackLevel])
    } else {
      // N adım önceki uyaranla eşleşmeyen bir uyaran seç.
      const alternatives = symbols.filter(
        (symbol) => symbol !== sequence[i - nBackLevel]
      )

      const randomIndex = Math.floor(
        Math.random() * alternatives.length
      )

      sequence.push(alternatives[randomIndex])
    }
  }

  return sequence
}
export default CreateStimulus