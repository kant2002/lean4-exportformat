theorem and_swap_demo (p q : Prop) (h : p ∧ q) : q ∧ p :=
  And.intro h.right h.left
