/*
   Copyright 2026 Hawxy (JT)

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */
namespace OneSchema.AspNetCore.Import;

/// <summary>
/// Invoked with the running import totals after each successfully processed batch.
/// Never invoked for a failed batch, so reported totals only ever include
/// completed work.
/// </summary>
public delegate Task OneSchemaImportProgressCallback(
    OneSchemaImportProgress progress,
    CancellationToken cancellationToken);
