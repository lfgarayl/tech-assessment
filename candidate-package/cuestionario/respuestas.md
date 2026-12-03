# Answers

Write each answer under the block with the same id. Decision first, then reasoning. Do not copy the scenario back; use its figures and constraints.

---

## Q01
*About 200 words.*

The first thing to do is to diagnose the execution plan and in parallel create a better index. 

Since the problem is probably on the data management, my first checks would be to see if the problem was a execution plan in cache for a specific customer and not a large one, It can be as simple as reverse an execution plan since it does not require code changes, also I would take a look at pagination, if it is returning all the rows then that is the issue. 

The fix for the index comes since it seems to fragile one index for more than 200k rows, the index can be created with the customer_id and the created_at, in that way it query with the records already ordered by date. 

Regarding the assignments for the 3 devs, I would assign each person for the different areas so the work is in parallel, one for execution plan diagnose, one for index fix and one for preparing the demo flow.

I would postpone any kind of CPU increase or infrastructure change since we are close to demo. I would discard issues in the frontend or cache changing, it might affect other scenarios, so no infrastructure changes.

The plan would change if the execution plan did not changed, so probably there is another query or job taking the CPU, there are deadlocks, if pagination is all that is needed.
---

## Q02
*Write the message itself, 120-200 words.*

 Hello MR [Operations Director Name],

 I would like to give you as much context as I can in this message to help you understand the recent issues we are having with the document-upload service, cause and possible solutions with the ETAs. 

 As you know the document-upload service is failing for 35% of uploads since 14:10 today, it is already affecting a major process in the company along with the payroll process that run on Friday EOD. So our team with urgency started the analysis and we noticed a possible issue with the storage quota, part of our team are still working in the diagnose since we want to make sure that this is the root cause of the issue and discard other problems as well.

We have two possible solutions for this that can be complementary, the first one is to do a configuration change that I can make by myself and can take up to one hour and a capacity request to the infrastructure team that normally takes one business day, I suggest to take actions immediately while in paralell we are still confirming our findings, if the solution is not completed then we probably will have time to find another solution before Friday EOD or if any other issue comes up after diagnose.

Thanks for your attention and I will be ready for any desicion you make.

---

## Q03
*About 250 words.*

(your answer)

---

## Q04
*About 200-250 words.*

(your answer)

---

## Q05
*About 250 words.*

(your answer)

---

## Q06
*About 200-250 words.*

(your answer)

---

## Q07
*Write the message itself, 120-200 words.*

(your answer)

---

## Q08
*About 200-250 words.*

(your answer)

---

## Q09
*About 250-300 words.*

(your answer)

---

## Q10
*About 200-250 words.*

(your answer)

---

## Q11
*About 250-300 words.*

(your answer)

---

## Q12
*About 250 words.*

(your answer)

---

## Q13
*Write the note itself, 120-200 words.*

(your answer)

---

## Q14
*About 200 words.*

(your answer)

---

## Q15
*About 250 words.*

(your answer)

---

## Q16
*Write the message itself, 120-200 words.*

(your answer)
