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

I would use a modular monolith in .Net, for the document generation I would isolate it in a queue worker and use API Gateway for the APIs

 I would give priority to a monolith made modular, where everything has it's own schema. The Pricing since it changes weekly is a fair candidate for a Data Driven implementation to define it's rules and make it in a way that does not required deployments, a modular monolith made well and structure give space for future extraction of independent services as well. The reason for document generation desicion is that is a heavy load process, so we put it behind a queue and avoid blocking traffic. Related to the API Gateway it will give us the versatility for partner/b2b authentication and API versions per partner if necessary.

I would give up the independent deployments, the affect of the whole process when a severe bug appears (which I would mitigate with multiple instances)

I am discarding microservices, the reason is the operational cost of 4 devs and 1 QA, I mean with the complexity that will put in the code, separate pipelines and the transaction mantainance for mostly relational data might not fit in the expected time. Will probably requried specialized infra team to accomplish the time.

My decision would change if we have more people in the team (create independent teams), there is more time, or maybe one of the modules require multiple deployments weekly.

---

## Q04
*About 200-250 words.*

This design hurts the most in the duplicated calculation of discounts, since are in the backend and the frontend, so the risk of bugs due to de-synchronization is high. The other issue that I find is the multiple things that the components of the FE and BE are doing, it is not allowing the unit tests to be created accordingly by not accomplishing the single responsibility, the current way each component cannot be tested individually and breaks the whole testability set of the application, using separation of concerns allows the modularity and singularity of each process to be successfully integrated and mantained.

The fix is to create a DiscountCalculator to resolve the first issue, and take the whole discount logic from the client, everything behind an API in charge of this. Separate the process of email, that are more risky to fail in multiple scenarios and leave the respective resiliency policies, not just for this but for all APIs.

For Angular the process is the same, extract calls to interceptors and everything to it's correspondant component.

Regarding violations I would leave things like DBContext not in repository layer, since EF core helps with this structure.

My desicion would change if there is a rule that requires the calculations to be done in the Frontend.

---

## Q05
*About 250 words.*

The first thing to do is to propose to the product owner some candidates to be left of the sprint, giving him enough context on the timing issue we have as a team.

I would propose to postpone the document approval, I won't give up on anything related to security, size or error handling since it might require more days just in case we find issues in the tight schedule. 

I am assuming that the team is 3 to 4 people due to the sprint capacity, so I would verify the most heavy work into the most experienced team members, so things like size limits and file types that requires most attention would be assigned to them, and 2 more people for malware scanning, document approval and upload failing

The acceptance criteria for the most important slice would be to have a functional, secured and well limited document upload feature, this should cover the file types, size limits and upload fails.

What would make me change the plan is the change of the team velocity, product owner assuming the possible problems when delivering everything in such short time, or product owner postponing the delivery for next sprint.

---

## Q06
*About 200-250 words.*

This is a possible thread pool starvation, so I would capture first the thread count during the peaks, check any threads stuck in .Result or .Wait, check any kind of new HttpClient without closure, missing timeouts.

To contain I would try to go with mutiple techniques like circuit breakers, to cut the calls whe there are no response, concurrency limits, and fallbacks if it can be allowed to redirect to a second API. For testing this is very important to include a feature flag that allows us to measure the changes directly in an environment, related to the assignments I would take 3 devs, 2 for the changes and 1 for measurement and creating the tests and load tests for this.

I would discard full rollback or more CPU memory, none of them solve the problem.

The plan would change if the results of the investigation shows no blocked threads.

---

## Q07
*Write the message itself, 120-200 words.*

Hello team, I have read the comments and suggestions of your proposal on upgrading the framework version and the replacement of the state management in Angular, first of all I truly appreciate to put this on the table since it is very important for the application and the company these kind of improvements and concern raising in order to be better. I have noticed these problems in the last weeks that is why I support the requirement you are asking for, but I will need to reshape this proposal. The big problem here is the timeline we have in our hands, as you know we will have a major client release in 3 weeks, and the time we got left I would use it to prepare for that release. My major concern is to not overload your work in these final stages along with the changes you are proposing.

So based on this my proposal is to separate part of the time in the next sprint to analyze carefully the activities to be done for this in order to categorize it as technical debt and have it in the space we will have on each sprint for these kind of problems. In that way we come with information, data and estimations to escalate it as soon as possible once the major release is finished.

Again thanks for your concerns and it will be always welcomed from my side to improve your work and make our life easier.

---

## Q08
*About 200-250 words.*

(your answer)

---

## Q09
*About 250-300 words.*

The migration strategy would be to rehost the application and later strangle the 2 critical modules with issues, but for that I would use 3 phases, since it is a monolith it probably will keep working with most of the Azure applications and also SQL server, but we need to make sure that it does,  so:
Phase 1: analyze and create the inventory of the stored procedures,  prepare the observability processes for measurement and stability checks, and here is where we need to create the smoke tests for the 2 critical modules we need a security net when we migrate.
Phase 2: Rehost (lift and shift) to app service or VM and SQL managed Instance. In here we need to sync continuosly the DB , do multiple tests before the downtimes and prepare the downtime as well.
Phase 3: Strangler pattern, for the 2 modules criticals, so inverse proxy in front, the routing of the new module goes to .Net 10 and the rest keeps in .Net framework. Here is where the observability tools and the analysis of phase 1 gives us information about the stored procedures that won't be required and the modernization of the test will help improve the process. 

The point of no return is when the cloud database is writing in prod and there is no sync with the on-premise DB.

Discarding the rewriting of the whole application to modern .Net, or SPs to EF Core, neither containerization since brings no benefits to the 2000 daily users. 

My plan would change if we found that there are modules to coupled, specially the critical, deadline changes.


---

## Q10
*About 200-250 words.*

I am using Azure SQL, one table with common columns and a metadata column that will help on type specific attributes. Much easier to configure and mantain and the knowledge on how SQL server works applies in here so much better than Cosmos DB.

I am discarding Cosmos DB due to the nightly join that will probably required a couple of configuration changes in order to make it work properly, also the team does not know Cosmos DB, so is a risk to use it.

---

## Q11
*About 250-300 words.*

For me the compliance is highly important, since it is legal requirement, but I would confirm with the auditor and privacy officer, do we need GET requests and health checks, maybe onle the ones that changes data, can personal data be replaced by tokens, and most important, can we wait hours to retrieve a record?.

So for this a middleware gets the request/response, extract the secrets and put the record in a memory queue, another process gets it, compress it and saves it in a blob storage.

---

## Q12
*About 250 words.*

Two stakeholders ask for opposite things about a purchase-order workflow. The sales director wants to remove the approval step to bring the cycle from three days to the same day; the team estimates 15% of deals are lost today because of the delay. The compliance lead requires a second approver for amounts above 50,000. The product owner suggests "just add a checkbox to skip approval". Your team of six has a three-week window.

How do you proceed? What do you do first? What requirement or requirements do you end up writing, including any non-functional ones? What do you discard and why? What would make you change your decision?

Both aproaches are good to coexist, to comply this in 3 weeks is more than enough with the amount of team members, the first thing is to get to an agreement with the two stakeholders, probably get an alert to be approvedd sooner or just put as optional the approval process, so most likely the Aceptance Criteria will look like this "All purchase-order will have a checkbox to skip approval but the ones that are over 50,000 won't have it and it will require a second approver" since the compliance lead is leaving a strict restriction on this.

So for a non functional requirement like usability I would write a requirement that will help improve the process and have a much easier behavior on the application

I would discard to remove the approval since the compliance lead is the one who we need to listen in order to have the legal terms ready.

My decision would change if the second approval is required. 

---

## Q13
*Write the note itself, 120-200 words.*

Hello sir,

Regarding the onboard for the second external partner, is my duty to communicate a concern I am having related to the date where the integration will be starting. As you know we have had several defects in the last three integrations that has cost us about 120 hours of support, so the first risk that we need to mitigate is that when we are integrating new partners into our system this problem can increase every week of the onboarding process. There is a small cost we can afford if we use our 2 developers, that are ready and aware of the changes that needs to be made in order to automate the contract tests and a pipeline gate, this will help us measure, improve and verify that the path we are following is safe for the new integrations.

I sincerely believe that proceeding this way will help us all to have a transparent, easier and more important less risky process in the integation process with low cost for our company.

Of course if you hace any other proposals and/or comments that I might not be aware of, please let me know so we can plan properly.


---

## Q14
*About 200 words.*

(your answer)

---

## Q15
*About 250 words.*



Common Reuse Principle, that is the first since a service that use five methods breaks because of changes of the others. Single responsibility, since there is no single purpose in Utils tools with so much responsibilities.

For this I would version the package, so we need to stop redeploying everything at once. most important run all 4 services tests before publishing a new version. After the release I would split the package into smaller ones, then business rules to the correspondant service and later delete unused code.

The simple helpers are copied into each service. is better than having a big dependency, so the business rules are not copied , just stay shared and versioned.

---

## Q16
*Write the message itself, 120-200 words.*

Hello Sir,

I would like you to know the results of our pilot in this last 6 weeks related to the inclusion of AI coding assistants:
1. The number of pull requests rose 30%: It means that we where able to have more code ready in less time, just a clarification, this is only code prepared to be reviewed.
2. Review time rose 25%: This is as expected, since the coding time has been reduced and more code is delivered the time for reviewing is being much larger, so in this case we require more senior/tech leads ready to review the code that is being pushed.
3. Two defects were traced to generated code that was not reviewed: Much less than expected, there will always be a percentage of code with defects, this happens due to the lack of context in most of the new features, it can be mitigated with some AI tools we can explore and of course measure to have the exact percentage of defects created after AI usage in the applications.
4. Test coverage did not change: As expected, we had a good test coverage then it did not changed, but what we improved thanks to the AI inclusion was the quality of the tests, since we are able to tests multiple scenarios that we did not considered before.

Please take into consideration these results for your desicion, remember that this is only a pilot of 6 Engineers plus me, so might be different in multiple teams, with much alrget or complex tasks to be resolved that from time to time we need to start measuring the same way you are doing it with us.
