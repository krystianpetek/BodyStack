import { useState, type FormEvent } from 'react'

/** Values of a small form in which every field is required. */
export function useFormFields<T extends Record<string, string>>(initial: T, onSubmit: (values: T) => void) {
  const [values, setValues] = useState(initial)
  const [showsMissing, setShowsMissing] = useState(false)
  const isMissing = (name: keyof T) => values[name].trim() === ''

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const names = Object.keys(values)
    const firstMissing = names.find(isMissing)
    setShowsMissing(firstMissing !== undefined)

    if (firstMissing === undefined) onSubmit(values)
    else event.currentTarget.querySelector<HTMLInputElement>(`[name="${firstMissing}"]`)?.focus()
  }

  const field = (name: keyof T & string, requiredText: string) => ({
    name,
    value: values[name],
    required: true,
    error: showsMissing && isMissing(name) ? requiredText : undefined,
    onChange: (event: { target: { value: string } }) =>
      setValues(current => ({ ...current, [name]: event.target.value })),
  })

  return { submit, field }
}
