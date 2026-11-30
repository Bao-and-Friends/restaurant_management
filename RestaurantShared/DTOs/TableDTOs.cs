using System;
using System.Collections.Generic;
using System.Text;

namespace RestaurantShared.DTOs
{
    public record AddTableRequest(string TenBan, int SucChua, string? MaBan = null);
}
