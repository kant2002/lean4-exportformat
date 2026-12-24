    1  metadata    exported by lean4export 3.1.0 from Lean 4.37.0-rc1 (commit 0b77e12952ad39077d80d8bd6b66d601f225c321), format 3.1.0
    2  name 1      And
    3  name 2      a
    4  expr 0      sort: Prop
    5  name 3      b
    6  expr 1      function type: Prop → Prop
    7  expr 2      function type: Prop → Prop → Prop
    8  name 4      And.intro
    9  name 5      left
   10  expr 3      bound variable: #1
   11  name 6      right
   12  expr 4      constant: And
   13  expr 5      bound variable: #3
   14  expr 6      application: And #3
   15  expr 7      bound variable: #2
   16  expr 8      application: And #3 #2
   17  expr 9      function type: #1 → And #2 #1
   18  expr 10     function type: #1 → #0 → And #1 #0
   19  expr 11     function type: ∀ {b : Prop}, #0 → b → And #0 b
   20  expr 12     function type: ∀ {a : Prop} {b : Prop}, a → b → And a b
   21  name 7      And.rec
   22  name 8      u
   23  level 1     parameter: u
   24  name 9      motive
   25  name 10     t
   26  expr 13     application: And #1
   27  expr 14     bound variable: #0
   28  expr 15     application: And #1 #0
   29  expr 16     sort: Sort u
   30  expr 17     function type: And #1 #0 → Sort u
   31  name 11     intro
   32  expr 18     constant: And.intro
   33  expr 19     bound variable: #4
   34  expr 20     application: And.intro #4
   35  expr 21     application: And.intro #4 #3
   36  expr 22     application: And.intro #4 #3 #1
   37  expr 23     application: And.intro #4 #3 #1 #0
   38  expr 24     application: #2 (And.intro #4 #3 #1 #0)
   39  expr 25     function type: ∀ (right : #2), #1 (And.intro #3 #2 #0 right)
   40  expr 26     function type: ∀ (left : #2) (right : #1), #0 (And.intro #2 #1 left right)
   41  expr 27     application: #2 #0
   42  expr 28     function type: ∀ (t : And #3 #2), #1 t
   43  expr 29     function type: (∀ (left : #2) (right : #1), #0 (And.intro #2 #1 left right)) → ∀ (t : And #2 #1), #0 t
   44  expr 30     function type: ∀ {motive : And #1 #0 → Sort u}, (∀ (left : #1) (right : #0), motive (And.intro #1 #0 left right)) → ∀ (t : And #1 #0), motive t
   45  expr 31     function type: ∀ {b : Prop} {motive : And #0 b → Sort u}, (∀ (left : #0) (right : b), motive (And.intro #0 b left right)) → ∀ (t : And #0 b), motive t
   46  expr 32     function type: ∀ {a : Prop} {b : Prop} {motive : And a b → Sort u}, (∀ (left : a) (right : b), motive (And.intro a b left right)) → ∀ (t : And a b), motive t
   47  expr 33     application: #2 #1
   48  expr 34     application: #2 #1 #0
   49  expr 35     function: fun (right : #3) => #1 #0 right
   50  expr 36     function: fun (left : #3) (right : #2) => #0 left right
   51  expr 37     function: fun (intro : ∀ (left : #2) (right : #1), #0 (And.intro #2 #1 left right)) (left : #2) (right : #1) => intro left right
   52  expr 38     function: fun (motive : And #1 #0 → Sort u) (intro : ∀ (left : #1) (right : #0), motive (And.intro #1 #0 left right)) (left : #1) (right : #0) => intro left right
   53  expr 39     function: fun (b : Prop) (motive : And #0 b → Sort u) (intro : ∀ (left : #0) (right : b), motive (And.intro #0 b left right)) (left : #0) (right : b) => intro left right
   54  expr 40     function: fun (a : Prop) (b : Prop) (motive : And a b → Sort u) (intro : ∀ (left : a) (right : b), motive (And.intro a b left right)) (left : a) (right : b) => intro left right
   55  inductive   And : Prop → Prop → Prop
                     (2 parameters, 0 indices)
                   constructor And.intro : ∀ {a : Prop} {b : Prop}, a → b → And a b  (2 fields)
                   recursor And.rec.{u} : ∀ {a : Prop} {b : Prop} {motive : And a b → Sort u}, (∀ (left : a) (right : b), motive (And.intro a b left right)) → ∀ (t : And a b), motive t
                     on And.intro: fun (a : Prop) (b : Prop) (motive : And a b → Sort u) (intro : ∀ (left : a) (right : b), motive (And.intro a b left right)) (left : a) (right : b) => intro left right
   56  name 12     And.right
   57  name 13     self
   58  expr 41     function type: And #1 #0 → #0
   59  expr 42     function type: ∀ {b : Prop}, And #0 b → b
   60  expr 43     function type: ∀ {a : Prop} {b : Prop}, And a b → b
   61  expr 44     field of And: #0.2
   62  expr 45     function: fun (self : And #1 #0) => self.2
   63  expr 46     function: fun (b : Prop) (self : And #0 b) => self.2
   64  expr 47     function: fun (a : Prop) (b : Prop) (self : And a b) => self.2
   65  theorem     And.right : ∀ {a : Prop} {b : Prop}, And a b → b
                     := fun (a : Prop) (b : Prop) (self : And a b) => self.2
   66  name 14     And.left
   67  expr 48     function type: And #1 #0 → #1
   68  expr 49     function type: ∀ {b : Prop}, And #0 b → #0
   69  expr 50     function type: ∀ {a : Prop} {b : Prop}, And a b → a
   70  expr 51     field of And: #0.1
   71  expr 52     function: fun (self : And #1 #0) => self.1
   72  expr 53     function: fun (b : Prop) (self : And #0 b) => self.1
   73  expr 54     function: fun (a : Prop) (b : Prop) (self : And a b) => self.1
   74  theorem     And.left : ∀ {a : Prop} {b : Prop}, And a b → a
                     := fun (a : Prop) (b : Prop) (self : And a b) => self.1
   75  name 15     and_swap_demo
   76  name 16     p
   77  name 17     q
   78  name 18     h
   79  expr 55     application: And #1 #2
   80  expr 56     function type: And #1 #0 → And #0 #1
   81  expr 57     function type: ∀ (q : Prop), And #0 q → And q #0
   82  expr 58     function type: ∀ (p : Prop) (q : Prop), And p q → And q p
   83  expr 59     application: And.intro #1
   84  expr 60     application: And.intro #1 #2
   85  expr 61     constant: And.right
   86  expr 62     application: And.right #2
   87  expr 63     application: And.right #2 #1
   88  expr 64     application: And.right #2 #1 #0
   89  expr 65     application: And.intro #1 #2 (And.right #2 #1 #0)
   90  expr 66     constant: And.left
   91  expr 67     application: And.left #2
   92  expr 68     application: And.left #2 #1
   93  expr 69     application: And.left #2 #1 #0
   94  expr 70     application: And.intro #1 #2 (And.right #2 #1 #0) (And.left #2 #1 #0)
   95  expr 71     function: fun (h : And #1 #0) => And.intro #0 #1 (And.right #1 #0 h) (And.left #1 #0 h)
   96  expr 72     function: fun (q : Prop) (h : And #0 q) => And.intro q #0 (And.right #0 q h) (And.left #0 q h)
   97  expr 73     function: fun (p : Prop) (q : Prop) (h : And p q) => And.intro q p (And.right p q h) (And.left p q h)
   98  theorem     and_swap_demo : ∀ (p : Prop) (q : Prop), And p q → And q p
                     := fun (p : Prop) (q : Prop) (h : And p q) => And.intro q p (And.right p q h) (And.left p q h)
