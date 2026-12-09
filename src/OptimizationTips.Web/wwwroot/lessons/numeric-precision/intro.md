## The ticket

> **CHURN-77:** The nightly churn-risk scoring step has grown from seconds to many minutes since we onboarded the new markets, and it now pushes the retention team's call list past their morning stand-up. Can we make scoring fast enough to run hourly?

The data team trained a **logistic regression** to predict which customers are about to leave. Every night the job loads 12 features per customer from the feature store (age, tenure, monthly spend, support calls, late payments, logins, ...), **standardizes** each feature (subtract the column's mean, divide by its standard deviation, exactly what scikit-learn's `StandardScaler` does), computes a weighted sum, and turns it into a probability with the logistic function. Everyone at 50% risk or more goes on the retention team's call list.

The scoring step was written in C# by the data team, and they made one deliberate choice: **`decimal` everywhere**, "so that nothing gets lost to floating-point rounding". The pipeline is LINQ from start to finish, and it reads almost like the math.

With a few thousand customers nobody noticed. With hundreds of thousands it's one of the slowest steps in the job, and the reason is in that choice of number type. `decimal` is exact for money, but there's no hardware for it: every operation is a function call. And in this job its exactness buys nothing at all, because the inputs are `float` to begin with.

### What you'll learn

- What `decimal`, `double` and `float` cost, and why `decimal` is a hundred times slower in a loop
- Why a division costs several multiplications, and the standard trick to avoid it
- Folding a standardization step into a linear model's weights, and why one long chain of additions is slow
- When `float` pays off and is accurate enough (ML features, scores, weights), and when it isn't (long sums, money, counters)
- Why NumPy and PyTorch default to float64 and float32 respectively
