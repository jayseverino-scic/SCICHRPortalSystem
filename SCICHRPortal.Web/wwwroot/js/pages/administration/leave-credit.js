(function ($) {
    const api = new ApiHelper();
    const formHelper = new FormHelper();
    const dateHelper = new DateHelper();
    // const rules = HolidayFormRules;
    let grid;

    function openForCreate() {
        editAssignments = [];
        editAllProjects = false;
        const form = $('#leave-credit-form')[0];
        form.reset();
        $('#LeaveCreditId').val(0);
        $('#leave-credit-modal-btn').text('Add');
        $('#leave-credit-modal').modal('show');
    }

    function openForEdit(row) {
        const form = $('#leave-credit-form')[0];
        form.reset();
        $('#LeaveCreditId').val(row.leaveCreditId);
        $('#EmployeeNo').val(row.employeeNo);
        $('#EmployeeName').val(row.employeeName);
        $('#Position').val(row.position);
        $('#Rank').val(row.rank);
        $('#Status').val(row.status);
        $('#DateHired').val(dateHelper.formatShortLocalDate(row.dateHired));
        $('#LenghtOfService').val(row.lenghtOfService);
        $('#AvailableYearlyVLBalance').val(row.availableYearlyVLBalance);
        $('#VLUsed').val(row.vlUsed);
        $('#VLBalance').val(row.vlBalance);
        $('#AvailableYearlySLBalance').val(row.availableYearlySLBalance);
        $('#SLUsed').val(row.slUsed);
        $('#SLBalance').val(row.slBalance);
        $('#Remarks').val(row.remarks);
        $('#leave-credit-modal-btn').text('Update');
        $('#leave-credit-modal').modal('show');
    }

    async function submitForm(event) {
        event.preventDefault();
        const form = $(event.currentTarget);
        if (!form.valid()) return;
        const payload = rules.buildPayload({
            leaveCreditId: $('#LeaveCreditId').val(),
            employeeNo: $('#EmployeeNo').val(),
            employeeName: $('#EmployeeName').val(),
            position: $('#Position').val(),
            rank: $('#Rank').val(),
            status: $('#Status').val(),
            dateHired: $('#DateHired').val(),
            lenghtOfService: $('#LenghtOfService').val(),
            availableYearlyVLBalance: $('#AvailableYearlyVLBalance').val(),
            vlUsed: $('#VLUsed').val(),
            vlBalance: $('#VLBalance').val(),
            availableYearlySLBalance: $('#AvailableYearlySLBalance').val(),
            slUsed: $('#SLUsed').val(),
            slBalance: $('#SLBalance').val(),
            remarks: $('#Remarks').val()
        });
        const editing = payload.leaveCreditId > 0;

        $('#busy-indicator-container').removeClass('d-none');
        const request = {
            url: 'Authenticated/LeaveCredit',
            data: payload,
            requestOrigin: `${$('.tab-pane.active .title').text()} Tab`,
            requesterName: $('#current-user').text()
        };
        try {
            const response = editing ? await api.put(request) : await api.post(request);
            if (response.ok) {
                grid.ajax.reload(null, false);
                toastr.success('Success');
                $('#leave-credit-modal').modal('hide');
            } else if (response.status === 403) {
                noAccessAlert();
            } else {
                const error = await response.json().catch(() => null);
                Swal.fire('Error!', error?.message || 'Could not save leave credit.', 'error');
            }
        } catch (_error) {
            Swal.fire('Error!', 'Could not save leave credit. Please try again.', 'error');
        } finally {
            $('#busy-indicator-container').addClass('d-none');
        }
    }

    function textColumn(title, field) {
        return {
            title, data: field, className: 'noVis dt-center',
            render: (data, type) => type === 'display' ? rules.escapeHtml(data) : data
        };
    }

    function initializeGrid() {
        grid = $('#leave-credit-grid').DataTable({
            bLengthChange: true,
            lengthMenu: [[5, 10, 20, 40, 80], [5, 10, 20, 40, 80]],
            bFilter: true, bInfo: true, serverSide: true, bSort: false,
            scrollY: '350px', scrollX: true, pageLength: 5,
            dom: '<"pull-left">lBf<"pull-right">tipr',
            ajax: async (params, success) => {
                const page = Math.floor(params.start / params.length) + 1;
                const response = await api.get({
                    url: `Authenticated/LeaveCredit/Filter?pageNumber=${page}&pageSize=${params.length}&searchKeyword=${encodeURIComponent(params.search.value)}`
                });
                if (!response.ok) {
                    success({ recordsFiltered: 0, recordsTotal: 0, data: [] });
                    return;
                }
                const json = await response.json();
                success({ recordsFiltered: json.total, recordsTotal: json.total, data: json.data });
            },
            columns: [
                {
                    title: 'No.', data: 'leaveCreditId', className: 'noVis dt-center',
                    render: (_data, _type, _row, meta) => meta.settings._iDisplayStart + meta.row + 1
                },
                textColumn('Employee No', 'employeeNo'),
                textColumn('Employee Name', 'employeeName'),
                textColumn('Position', 'position'),
                textColumn('Rank', 'rank'),
                textColumn('Status', 'status'),
                {
                    title: 'Date Hired', data: 'dateHired', className: 'noVis dt-center',
                    render: data => dateHelper.formatShortLocalDate(data)
                },
                {
                    title: 'Length of Service', data: 'lengthOfService', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'Available Yearly VL Bal.', data: 'availableYearlyVlBalance', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'VL Used', data: 'vlUsed', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'VL Balance', data: 'vlBalance', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'Available Yearly SL Bal.', data: 'availableYearlySlBalance', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'SL Used', data: 'slUsed', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                {
                    title: 'SL Balance', data: 'slBalance', className: 'noVis dt-center',
                    render: data => _numberHelper.formatCommaSeperator(data)
                },
                textColumn('Remarks', 'remarks'),
                {
                    data: 'leaveCreditId', width: '3em', className: 'noVis dt-center',
                    render: (data, type) => type === 'display'
                        ? `<a href="#" class="m-1 icon-edit" data-id="${Number(data)}"><i class="fas fa-edit"></i></a>` +
                          `<a href="#" class="m-1 icon-delete" data-id="${Number(data)}" data-endpoint="Authenticated/LeaveCredit" data-table="leave-credit-grid"><i class="fas fa-trash border-icon"></i></a>`
                        : ''
                }
            ]
        });
        $('#leave-credit-grid tbody').on('click', '.icon-edit', function (event) {
            event.preventDefault();
            openForEdit(grid.row($(this).closest('tr')).data());
        });
        $('#leave-credit-grid tbody').on('click', '.icon-delete', function (event) {
            const row = grid.row($(this).closest('tr')).data();
            formHelper.deleteRecord(event, row.leaveCreditName, 'timekeeping');
        });
    }

    $(document).ready(function () {
        $('#add-button').on('click', openForCreate);
        $('#leave-credit-form').on('submit', submitForm);
        initializeGrid();
    });
})(jQuery);
